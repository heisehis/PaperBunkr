using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.SmartLists;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.ViewModels;

public partial class SmartScreenViewModel : ViewModelBase
{
    private readonly Action<int> _goToSeries;
    private readonly Action<int> _goToBook;
    private readonly IFilePickerService? _filePicker;
    private readonly IActivityService? _activity;

    public SmartScreenViewModel(
        Action<int> goToSeries,
        Action<int> goToBook,
        bool loadOnConstruction = true,
        IFilePickerService? filePicker = null,
        IActivityService? activity = null)
    {
        _goToSeries = goToSeries;
        _goToBook = goToBook;
        _filePicker = filePicker;
        _activity = activity;
        BuiltInLists = new ObservableCollection<SmartListSummary>();
        MaintenanceLists = new ObservableCollection<SmartListSummary>();
        CustomLists = new ObservableCollection<SmartListSummary>();
        SeriesLists = new ObservableCollection<SmartListSummary>();
        NovelLists = new ObservableCollection<SmartListSummary>();
        Results = new ObservableCollection<IssueCardSample>();
        SeriesResults = new ObservableCollection<SeriesCardSample>();
        NovelResults = new ObservableCollection<BookCardSample>();

        if (loadOnConstruction)
        {
            RefreshSidebar();
        }
    }

    private static readonly string[] MaintenanceListNames = ["Missing Files", "Duplicate Candidates"];

    private int? _activeSmartListId;
    private SmartList? _workingList;

    public bool CanSaveList => _workingList is not null && !IsReadOnly;

    public bool CanDuplicateList => _workingList is not null;
    private IReadOnlyList<VirtualTagOption> _virtualTagOptions = [];

    public ObservableCollection<SmartListSummary> BuiltInLists { get; }
    public ObservableCollection<SmartListSummary> MaintenanceLists { get; }
    public ObservableCollection<SmartListSummary> CustomLists { get; }
    public ObservableCollection<SmartListSummary> SeriesLists { get; }
    public ObservableCollection<SmartListSummary> NovelLists { get; }

    public ObservableCollection<SmartListSummary> PluginLists { get; } = new();

    private readonly Dictionary<int, Command> _pluginListCommands = new();
    private int? _activePluginListId;
    private PluginHostService? _pluginHost;
    private Command? _groupedReviewCommand;

    public bool HasPluginHost => _pluginHost is not null;

    public ObservableCollection<PluginGroupRowViewModel> GroupedReviewRows { get; } = new();

    [ObservableProperty]
    private bool _isGroupedReviewOpen;

    [ObservableProperty]
    private bool _isResolveArmed;

    private DispatcherTimer? _resolveArmRevertTimer;

    public int GroupedReviewDeleteCount => GroupedReviewRows.Sum(r => r.DeleteCount);

    public bool HasGroupedReviewDeletions => GroupedReviewDeleteCount > 0;

    public string ResolveAllLabel => IsResolveArmed
        ? $"Confirm delete {GroupedReviewDeleteCount} file{(GroupedReviewDeleteCount == 1 ? "" : "s")}?"
        : $"Delete {GroupedReviewDeleteCount} duplicate file{(GroupedReviewDeleteCount == 1 ? "" : "s")}";

    private void NotifyGroupedReviewChanged()
    {
        OnPropertyChanged(nameof(GroupedReviewDeleteCount));
        OnPropertyChanged(nameof(HasGroupedReviewDeletions));
        OnPropertyChanged(nameof(ResolveAllLabel));
    }

    [RelayCommand]
    private void CloseGroupedReview()
    {
        IsGroupedReviewOpen = false;
        CancelResolveArm();
        GroupedReviewRows.Clear();
        _groupedReviewCommand = null;
    }

    private void CancelResolveArm()
    {
        _resolveArmRevertTimer?.Stop();
        _resolveArmRevertTimer = null;
        IsResolveArmed = false;
    }

    [RelayCommand]
    private async Task ResolveAll()
    {
        if (!IsResolveArmed)
        {
            IsResolveArmed = true;
            OnPropertyChanged(nameof(ResolveAllLabel));
            _resolveArmRevertTimer?.Stop();
            _resolveArmRevertTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _resolveArmRevertTimer.Tick += (_, _) =>
            {
                CancelResolveArm();
                OnPropertyChanged(nameof(ResolveAllLabel));
            };
            _resolveArmRevertTimer.Start();
            return;
        }

        CancelResolveArm();

        var command = _groupedReviewCommand;
        var rows = GroupedReviewRows.Where(r => !r.IsSkipped).ToList();

        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (var row in rows)
            {
                foreach (var book in row.Books.Where(b => b.Id != row.SelectedKeepIssueId))
                {
                    var issue = context.Issues.Find(book.Id);
                    if (issue is not null)
                    {
                        LibraryDeletionHelper.RemoveIssue(context, issue);
                    }
                }
            }

            context.SaveChanges();
        }

        CloseGroupedReview();
        if (command is not null)
        {
            await LoadPluginListAsync(_pluginListCommands.FirstOrDefault(kv => kv.Value == command).Key);
        }
    }

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
        RefreshPluginLists();
    }

    private void RefreshPluginLists()
    {
        PluginLists.Clear();
        _pluginListCommands.Clear();
        if (_pluginHost is null)
        {
            return;
        }

        int syntheticId = -1;
        foreach (var command in _pluginHost.Engine.GetCommands(PluginHooks.CreateBookList))
        {
            _pluginListCommands[syntheticId] = command;
            PluginLists.Add(new SmartListSummary
            {
                Id = syntheticId,
                Name = command.Name,
                TargetKind = SmartListTargetKind.Issue,
                IsActive = syntheticId == _activePluginListId,
                DeleteConfirm = null,
            });
            syntheticId--;
        }
    }

    private async Task LoadPluginListAsync(int syntheticId)
    {
        if (_pluginHost is null || !_pluginListCommands.TryGetValue(syntheticId, out var command) || command.Environment is null)
        {
            return;
        }

        _activeSmartListId = null;
        _activePluginListId = syntheticId;
        _workingList = null;
        RootGroup = null;
        ListName = command.Name;
        Subtitle = "Plugin smart list · recomputed each time it's opened";
        IsReadOnly = true;

        var result = await _pluginHost.RunCommandAsync(command, new CreateBookListHookGlobals { Environment = command.Environment! }).ConfigureAwait(true);

        Results.Clear();
        SeriesResults.Clear();
        NovelResults.Clear();

        if (result.ReturnValue is IEnumerable<PluginBookGroup> groups)
        {
            GroupedReviewRows.Clear();
            foreach (var group in groups)
            {
                var books = group.Books.Select(issue => new IssueCardSample
                {
                    Id = issue.Id,
                    SeriesId = issue.SeriesId,
                    Title = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
                    IsUnread = issue.LastPageRead is null or 0,
                    CoverBrush = SeriesCardSample.CoverBrushFor(issue.Series?.Name ?? "Unknown"),
                    CoverIssueId = issue.Id,
                    CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
                }).ToList();

                if (books.Count == 0)
                {
                    continue;
                }

                GroupedReviewRows.Add(new PluginGroupRowViewModel(group.Label, books, group.SuggestedKeepIssueId, NotifyGroupedReviewChanged));
            }

            _groupedReviewCommand = command;
            IsGroupedReviewOpen = true;
            NotifyGroupedReviewChanged();
            RefreshPluginLists();
            return;
        }

        if (result.ReturnValue is IEnumerable<Issue> issues)
        {
            using var context = PaperbunkrDb.CreateContext();
            var ids = issues.Select(i => i.Id).ToList();
            var loaded = context.Issues.Include(i => i.Series).Where(i => ids.Contains(i.Id)).ToList();
            foreach (var issue in loaded)
            {
                Results.Add(new IssueCardSample
                {
                    Id = issue.Id,
                    SeriesId = issue.SeriesId,
                    Title = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
                    IsUnread = issue.LastPageRead is null or 0,
                    CoverBrush = SeriesCardSample.CoverBrushFor(issue.Series!.Name),
                    CoverIssueId = issue.Id,
                    CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
                });
            }
        }

        MatchCountLabel = Results.Count.ToString();
        NotifyResultsChanged();
        RefreshSidebar();
        RefreshPluginLists();
    }

    [ObservableProperty]
    private SmartListGroupViewModel? _rootGroup;

    public ObservableCollection<IssueCardSample> Results { get; }

    public ObservableCollection<SeriesCardSample> SeriesResults { get; }

    public ObservableCollection<BookCardSample> NovelResults { get; }

    public bool HasResults => Results.Count > 0 || SeriesResults.Count > 0 || NovelResults.Count > 0;

    public bool HasIssueResults => Results.Count > 0;

    public bool HasSeriesResults => SeriesResults.Count > 0;

    public bool HasNovelResults => NovelResults.Count > 0;

    public string NoResultsMessage => _workingList?.TargetKind switch
    {
        SmartListTargetKind.Series => "No series match this list yet.",
        SmartListTargetKind.Novel => "No novels match this list yet.",
        _ => "No issues match this list yet.",
    };

    [ObservableProperty]
    private string _listName = string.Empty;

    [ObservableProperty]
    private string _subtitle = string.Empty;

    [ObservableProperty]
    private string _matchCountLabel = "0";

    [ObservableProperty]
    private bool _isReadOnly;

    [ObservableProperty]
    private bool _isMaintenanceExpanded = true;

    [RelayCommand]
    private void ToggleMaintenance() => IsMaintenanceExpanded = !IsMaintenanceExpanded;

    public void LoadSmartList(int smartListId)
    {
        _loadGeneration++;
        ApplySmartList(ReadSmartList(smartListId));
    }

    private int _loadGeneration;

    public async Task EnsureListLoadedAsync()
    {
        int generation = ++_loadGeneration;
        int? requested = _activeSmartListId;
        try
        {
            var load = await Task.Run(() => ReadSmartList(requested)).ConfigureAwait(true);
            if (generation == _loadGeneration)
            {
                ApplySmartList(load);
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Smart Lists async load failed ({ex.GetType().Name}: {ex.Message}) - loading synchronously.");
            if (generation == _loadGeneration)
            {
                RefreshSidebar();
                EnsureListLoaded();
            }
        }
    }

    private sealed record SmartLoad(
        int? SmartListId,
        SmartList? List,
        IReadOnlyList<VirtualTagOption> VirtualTags,
        List<SmartList> All,
        List<SmartList> IssueTrees,
        SmartListQueryBuilder.LibrarySnapshot Snapshot,
        Dictionary<int, int> SeriesAndNovelCounts);

    private static SmartLoad ReadSmartList(int? smartListId)
    {
        using var context = PaperbunkrDb.CreateContext();

        smartListId ??= context.SmartLists
            .OrderBy(s => s.IsSystem)
            .ThenBy(s => s.SortOrder)
            .Select(s => (int?)s.Id)
            .FirstOrDefault();

        var list = smartListId is int id ? SmartListTreeLoader.LoadWithTree(context, id) : null;

        IReadOnlyList<VirtualTagOption> virtualTags = context.VirtualTagDefinitions
            .Where(t => t.IsEnabled)
            .OrderBy(t => t.SortOrder)
            .Select(t => new VirtualTagOption(t.Id, t.Name))
            .ToList();

        var all = context.SmartLists.OrderBy(s => s.SortOrder).ToList();
        var trees = LoadTrees(context, all);
        var issueTrees = trees.Where(t => t.TargetKind == SmartListTargetKind.Issue).ToList();
        var snapshot = SmartListQueryBuilder.LoadSnapshot(
            context, issueTrees.SelectMany(t => SmartListQueryBuilder.Flatten(t.RootGroup)).ToList());

        var otherCounts = new Dictionary<int, int>();
        foreach (var seriesList in trees.Where(t => t.TargetKind == SmartListTargetKind.Series))
        {
            otherCounts[seriesList.Id] = SeriesSmartListQueryBuilder.MatchCount(context, seriesList);
        }

        foreach (var novelList in trees.Where(t => t.TargetKind == SmartListTargetKind.Novel))
        {
            otherCounts[novelList.Id] = NovelSmartListQueryBuilder.MatchCount(context, novelList);
        }

        return new SmartLoad(smartListId, list, virtualTags, all, issueTrees, snapshot, otherCounts);
    }

    private void ApplySmartList(SmartLoad load)
    {
        if (load.SmartListId is int requestedId)
        {
            _activeSmartListId = requestedId;
        }

        var list = load.List;
        if (list is null)
        {
            return;
        }

        _workingList = list;
        ListName = list.Name;
        IsReadOnly = list.IsSystem;
        Subtitle = list.IsSystem
            ? "Built-in smart list · read-only"
            : "Custom smart list · updates live as your library changes";

        _virtualTagOptions = load.VirtualTags;

        RootGroup = new SmartListGroupViewModel(
            list.RootGroup,
            list.TargetKind,
            onChanged: RecomputeMatchCount,
            isReadOnly: () => IsReadOnly,
            _virtualTagOptions,
            onRemove: null);

        if (list.TargetKind == SmartListTargetKind.Issue)
        {
            RecomputeMatchCount(load.Snapshot);
        }
        else
        {
            RecomputeMatchCount();
        }

        var matchCounts = load.IssueTrees.ToDictionary(t => t.Id, t => SmartListQueryBuilder.Evaluate(load.Snapshot, t).Count);
        foreach (var (id, count) in load.SeriesAndNovelCounts)
        {
            matchCounts[id] = count;
        }

        RefreshSidebarCore(load.All, matchCounts);
    }

    private static List<SmartList> LoadTrees(PaperbunkrDbContext context, IEnumerable<SmartList> lists) =>
        lists.Select(s => SmartListTreeLoader.LoadWithTree(context, s.Id)).OfType<SmartList>().ToList();

    public void EnsureListLoaded()
    {
        if (_activeSmartListId is int activeId)
        {
            LoadSmartList(activeId);
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var firstId = context.SmartLists
            .OrderBy(s => s.IsSystem)
            .ThenBy(s => s.SortOrder)
            .Select(s => (int?)s.Id)
            .FirstOrDefault();

        if (firstId is int id)
        {
            LoadSmartList(id);
        }
    }

    public void RefreshSidebar()
    {
        using var context = PaperbunkrDb.CreateContext();
        var all = context.SmartLists.OrderBy(s => s.SortOrder).ToList();
        var trees = LoadTrees(context, all);
        var issueTrees = trees.Where(t => t.TargetKind == SmartListTargetKind.Issue).ToList();

        var matchCounts = SmartListQueryBuilder.MatchCounts(context, issueTrees);
        foreach (var seriesList in trees.Where(t => t.TargetKind == SmartListTargetKind.Series))
        {
            matchCounts[seriesList.Id] = SeriesSmartListQueryBuilder.MatchCount(context, seriesList);
        }

        foreach (var novelList in trees.Where(t => t.TargetKind == SmartListTargetKind.Novel))
        {
            matchCounts[novelList.Id] = NovelSmartListQueryBuilder.MatchCount(context, novelList);
        }

        RefreshSidebarCore(all, matchCounts);
    }

    private void RefreshSidebarCore(List<SmartList> all, Dictionary<int, int> matchCounts)
    {
        BuiltInLists.Clear();
        MaintenanceLists.Clear();
        CustomLists.Clear();
        SeriesLists.Clear();
        NovelLists.Clear();

        foreach (var list in all)
        {
            int listId = list.Id;
            var summary = new SmartListSummary
            {
                Id = list.Id,
                Name = list.Name,
                MatchCount = matchCounts.TryGetValue(list.Id, out var mc) ? mc : 0,
                IsActive = list.Id == _activeSmartListId,
                TargetKind = list.TargetKind,
                DeleteConfirm = list.IsSystem
                    ? null
                    : new TwoStepConfirm(() => DeleteSmartList(listId), idleLabel: "Delete", armedLabel: "Confirm delete?"),
            };

            if (list.TargetKind == SmartListTargetKind.Series)
            {
                SeriesLists.Add(summary);
            }
            else if (list.TargetKind == SmartListTargetKind.Novel)
            {
                NovelLists.Add(summary);
            }
            else if (!list.IsSystem)
            {
                CustomLists.Add(summary);
            }
            else if (MaintenanceListNames.Contains(list.Name))
            {
                MaintenanceLists.Add(summary);
            }
            else
            {
                BuiltInLists.Add(summary);
            }
        }
    }

    private void DeleteSmartList(int smartListId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = context.SmartLists.Find(smartListId);
        if (list is null || list.IsSystem)
        {
            return;
        }

        context.SmartLists.Remove(list);
        context.SaveChanges();

        Dispatcher.UIThread.Post(() =>
        {
            if (_activeSmartListId == smartListId)
            {
                _activeSmartListId = null;
                EnsureListLoaded();
            }

            RefreshSidebar();
        });
    }

    [ObservableProperty]
    private bool _playEntranceAnimation;

    private void RecomputeMatchCount()
    {
        PlayEntranceAnimation = false;
        PlayEntranceAnimation = true;

        if (_workingList is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();

        if (_workingList.TargetKind == SmartListTargetKind.Series)
        {
            var transient = new SmartList { RootGroup = _workingList.RootGroup };
            SeriesResults.Clear();
            foreach (var series in SeriesSmartListQueryBuilder.Build(context, transient))
            {
                SeriesResults.Add(SeriesCardSample.FromSeries(series));
            }

            Results.Clear();
            NovelResults.Clear();
            MatchCountLabel = SeriesResults.Count.ToString();
            NotifyResultsChanged();
            return;
        }

        if (_workingList.TargetKind == SmartListTargetKind.Novel)
        {
            var transient = new SmartList { RootGroup = _workingList.RootGroup };
            NovelResults.Clear();
            foreach (var book in NovelSmartListQueryBuilder.Build(context, transient))
            {
                NovelResults.Add(BookCardSample.FromBook(book));
            }

            Results.Clear();
            SeriesResults.Clear();
            MatchCountLabel = NovelResults.Count.ToString();
            NotifyResultsChanged();
            return;
        }

        RecomputeMatchCount(SmartListQueryBuilder.LoadSnapshot(
            context, SmartListQueryBuilder.Flatten(_workingList.RootGroup).ToList()));
    }

    private void RecomputeMatchCount(SmartListQueryBuilder.LibrarySnapshot snapshot)
    {
        PlayEntranceAnimation = false;
        PlayEntranceAnimation = true;

        if (_workingList is null)
        {
            return;
        }

        var transient = new SmartList { RootGroup = _workingList.RootGroup };
        var matched = SmartListQueryBuilder.Evaluate(snapshot, transient);

        Results.Clear();
        SeriesResults.Clear();
        NovelResults.Clear();
        foreach (var issue in matched)
        {
            Results.Add(new IssueCardSample
            {
                Id = issue.Id,
                SeriesId = issue.SeriesId,
                Title = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
                IsUnread = issue.LastPageRead is null or 0,
                CoverBrush = SeriesCardSample.CoverBrushFor(issue.Series!.Name),
                CoverIssueId = issue.Id,
                CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
            });
        }

        MatchCountLabel = Results.Count.ToString();
        NotifyResultsChanged();
    }

    private void NotifyResultsChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasIssueResults));
        OnPropertyChanged(nameof(HasSeriesResults));
        OnPropertyChanged(nameof(HasNovelResults));
        OnPropertyChanged(nameof(NoResultsMessage));
    }

    [RelayCommand]
    private void SelectResult(IssueCardSample? issue)
    {
        if (issue is not null)
        {
            _goToSeries(issue.SeriesId);
        }
    }

    [RelayCommand]
    private void SelectSeriesResult(SeriesCardSample? series)
    {
        if (series is not null)
        {
            _goToSeries(series.SeriesId);
        }
    }

    [RelayCommand]
    private void SelectNovelResult(BookCardSample? book)
    {
        if (book is not null)
        {
            _goToBook(book.Id);
        }
    }

    [RelayCommand]
    private void AddCondition()
    {
        if (IsReadOnly || RootGroup is null)
        {
            return;
        }

        RootGroup.AddConditionCommand.Execute(null);
    }

    [RelayCommand]
    private void Save()
    {
        if (_workingList is null || IsReadOnly)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var existing = SmartListTreeLoader.LoadWithTree(context, _workingList.Id);
        if (existing is null)
        {
            return;
        }

        existing.Name = ListName;

        var root = existing.RootGroup;
        root.Mode = _workingList.RootGroup.Mode;
        context.SmartListConditions.RemoveRange(root.Conditions.ToList());
        context.SmartListConditionGroups.RemoveRange(root.ChildGroups.ToList());
        context.SaveChanges();

        var rebuilt = CloneGroup(_workingList.RootGroup);
        root.Conditions.AddRange(rebuilt.Conditions);
        root.ChildGroups.AddRange(rebuilt.ChildGroups);
        context.SaveChanges();

        LoadSmartList(existing.Id);
    }

    [RelayCommand]
    private void Cancel()
    {
        if (_activeSmartListId is int id)
        {
            LoadSmartList(id);
        }
    }

    [RelayCommand]
    private void Duplicate()
    {
        if (_workingList is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var clone = new SmartList
        {
            Name = $"{ListName} Copy",
            IsSystem = false,
            TargetKind = _workingList.TargetKind,
            SortOrder = context.SmartLists.Count(),
            RootGroup = CloneGroup(_workingList.RootGroup),
        };

        context.SmartLists.Add(clone);
        context.SaveChanges();
        LoadSmartList(clone.Id);
    }

    [RelayCommand]
    private async Task ImportComicRackList()
    {
        if (_filePicker is null)
        {
            return;
        }

        string? path = await _filePicker.PickOpenFileAsync("Import ComicRack Smart List", "cbl", "ComicRack list (.cbl)");
        if (path is null)
        {
            return;
        }

        var notes = new List<string>();
        int? importedId = null;
        try
        {
            switch (Paperbunkr.Data.ReadingLists.CblFile.Detect(path))
            {
                case Paperbunkr.Data.ReadingLists.CblFileKind.SmartList:
                    using (var context = PaperbunkrDb.CreateContext())
                    {
                        var result = Paperbunkr.Data.SmartLists.CeImport.SmartListFileImporter.Import(context, path);
                        notes.AddRange(result.Warnings.Select(w => w.ToString()));
                        if (result.RefusedReason is not null)
                        {
                            notes.Add(result.RefusedReason);
                        }

                        importedId = result.List?.Id;
                    }

                    break;
                case Paperbunkr.Data.ReadingLists.CblFileKind.ReadingList:
                    notes.Add($"'{System.IO.Path.GetFileName(path)}' is a reading list, not a smart list. Import it from the Reading screen.");
                    break;
                default:
                    notes.Add($"'{System.IO.Path.GetFileName(path)}' is not a ComicRack list.");
                    break;
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            notes.Add($"Couldn't read '{System.IO.Path.GetFileName(path)}': {ex.Message}");
        }

        if (importedId is int id)
        {
            RefreshSidebar();
            LoadSmartList(id);
        }

        CeImportAlerts.RaiseIfAny(_activity, notes, "smart list");
    }

    [RelayCommand]
    private void CreateNew() => CreateNewList(SmartListTargetKind.Issue);

    [RelayCommand]
    private void CreateNewSeriesList() => CreateNewList(SmartListTargetKind.Series);

    [RelayCommand]
    private void CreateNewNovelList() => CreateNewList(SmartListTargetKind.Novel);

    private void CreateNewList(SmartListTargetKind kind)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = new SmartList
        {
            Name = kind switch
            {
                SmartListTargetKind.Series => "New Series Smart List",
                SmartListTargetKind.Novel => "New Novel Smart List",
                _ => "New Smart List",
            },
            IsSystem = false,
            TargetKind = kind,
            SortOrder = context.SmartLists.Count(),
            RootGroup = new SmartListConditionGroup { Mode = SmartListGroupMode.And },
        };
        context.SmartLists.Add(list);
        context.SaveChanges();
        LoadSmartList(list.Id);
    }

    private SmartTemplateGalleryViewModel? _gallery;

    public SmartTemplateGalleryViewModel Gallery => _gallery ??= new SmartTemplateGalleryViewModel(CreateFromGallery);

    [RelayCommand]
    private void OpenGallery() => Gallery.Open(SmartListTargetKind.Issue);

    [RelayCommand]
    private void OpenSeriesGallery() => Gallery.Open(SmartListTargetKind.Series);

    [RelayCommand]
    private void OpenNovelGallery() => Gallery.Open(SmartListTargetKind.Novel);

    private void CreateFromGallery(SmartListTargetKind kind, SmartListTemplate? template)
    {
        if (template is null)
        {
            CreateNewList(kind);
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var list = SmartListTemplateCatalog.Instantiate(template);
        list.SortOrder = context.SmartLists.Count();
        context.SmartLists.Add(list);
        context.SaveChanges();
        LoadSmartList(list.Id);
    }

    [RelayCommand]
    private async Task SelectList(SmartListSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        if (summary.Id < 0 && _pluginListCommands.ContainsKey(summary.Id))
        {
            await LoadPluginListAsync(summary.Id);
        }
        else
        {
            LoadSmartList(summary.Id);
        }
    }

    public async Task OpenPluginListByKey(string pluginKeyAndCommandKey)
    {
        string[] parts = pluginKeyAndCommandKey.Split('|', 2);
        if (parts.Length != 2)
        {
            return;
        }

        var match = _pluginListCommands.FirstOrDefault(kv => kv.Value.PluginKey == parts[0] && kv.Value.Key == parts[1]);
        if (match.Value is null)
        {
            return;
        }

        await LoadPluginListAsync(match.Key);
    }

    private static SmartListConditionGroup CloneGroup(SmartListConditionGroup source)
    {
        var copy = new SmartListConditionGroup { Mode = source.Mode, SortOrder = source.SortOrder };

        int order = 0;
        foreach (var condition in source.Conditions.OrderBy(c => c.SortOrder))
        {
            copy.Conditions.Add(new SmartListCondition
            {
                Field = condition.Field,
                Operator = condition.Operator,
                Not = condition.Not,
                IgnoreCase = condition.IgnoreCase,
                Value = condition.Value,
                Value2 = condition.Value2,
                CustomValueName = condition.CustomValueName,
                VirtualTagId = condition.VirtualTagId,
                SearchMode = condition.SearchMode,
                SortOrder = order++,
            });
        }

        order = 0;
        foreach (var child in source.ChildGroups.OrderBy(g => g.SortOrder))
        {
            var childCopy = CloneGroup(child);
            childCopy.SortOrder = order++;
            copy.ChildGroups.Add(childCopy);
        }

        return copy;
    }
}
