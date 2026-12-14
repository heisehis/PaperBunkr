using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public sealed class SmartWallGroup
{
    public required string Title { get; init; }

    public required IReadOnlyList<SmartListSummary> Lists { get; init; }

    public required IReadOnlyList<SmartListSummary> Tiles { get; init; }

    public string CountLabel => Lists.Count == 1 ? "1 list" : $"{Lists.Count} lists";
}

public partial class SmartScreenViewModel : ViewModelBase
{
    private static readonly string[] MaintenanceListNames = ["Missing Files", "Duplicate Candidates"];

    private readonly Action<int> _goToSeries;
    private readonly Action<int> _goToBook;
    private readonly IFilePickerService? _filePicker;
    private readonly IActivityService? _activity;

    private SmartListMatcher _matcher = new();
    private IReadOnlyList<VirtualTagOption> _virtualTagOptions = [];
    private List<SmartList> _stored = [];
    private int? _activeSmartListId;
    private SmartList? _workingList;
    private int _loadGeneration;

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

        if (loadOnConstruction)
        {
            RefreshSidebar();
        }
    }

    public Action<int>? ReadIssue { get; set; }

    public Action<int>? ReadBook { get; set; }

    public Action<IReadOnlyList<int>>? EditIssues { get; set; }

    public Action<IReadOnlyList<int>>? EditBooks { get; set; }

    public Action<ToastRequest>? ShowToast { get; set; }

    public Action<ToastRequest>? CloseToast { get; set; }

    public Action<string?, Action<string>>? PromptForName { get; set; }

    public Action? CommandBoxRequested { get; set; }

    public Action? ThemeToggleRequested { get; set; }

    public Action<IReadOnlyCollection<int>>? IssuesMarkedRead { get; set; }

    public ObservableCollection<SmartListSummary> BuiltInLists { get; } = new();

    public ObservableCollection<SmartListSummary> MaintenanceLists { get; } = new();

    public ObservableCollection<SmartListSummary> CustomLists { get; } = new();

    public ObservableCollection<SmartListSummary> SeriesLists { get; } = new();

    public ObservableCollection<SmartListSummary> NovelLists { get; } = new();

    public ObservableCollection<SmartListSummary> RailLists { get; } = new();

    public ObservableCollection<SmartWallGroup> WallGroups { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsKindAll), nameof(IsKindIssue), nameof(IsKindSeries), nameof(IsKindNovel), nameof(KindIndex))]
    private SmartListTargetKind? _kindFilter;

    public bool IsKindAll => KindFilter is null;

    public bool IsKindIssue => KindFilter == SmartListTargetKind.Issue;

    public bool IsKindSeries => KindFilter == SmartListTargetKind.Series;

    public bool IsKindNovel => KindFilter == SmartListTargetKind.Novel;

    public int KindIndex => KindFilter switch
    {
        SmartListTargetKind.Issue => 1,
        SmartListTargetKind.Series => 2,
        SmartListTargetKind.Novel => 3,
        _ => 0,
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListOpen), nameof(ShowRulesPanel), nameof(ShowDraftBar), nameof(ShowSelectionBar))]
    private bool _isWallOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRulesPanel))]
    private bool _isRulesOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasList), nameof(IsListOpen), nameof(ShowRulesPanel), nameof(CanSaveList), nameof(CanDuplicateList), nameof(CanDeleteList), nameof(CanEditRules))]
    private bool _isPluginList;

    public bool HasList => _workingList is not null || IsPluginList;

    public bool IsListOpen => !IsWallOpen && HasList;

    public bool ShowRulesPanel => IsRulesOpen && !IsWallOpen && !IsPluginList && _workingList is not null;

    public bool CanSaveList => _workingList is not null && !IsReadOnly && IsDirty;

    public bool CanDuplicateList => _workingList is not null;

    public bool CanDeleteList => _workingList is not null && !IsReadOnly;

    public bool CanEditRules => _workingList is not null && !IsReadOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveList), nameof(CanDeleteList), nameof(CanEditRules), nameof(DuplicateLabel))]
    private bool _isReadOnly;

    [ObservableProperty]
    private string _listName = string.Empty;

    [ObservableProperty]
    private string _eyebrow = string.Empty;

    [ObservableProperty]
    private IBrush _listBrush = Brushes.Gray;

    [ObservableProperty]
    private SmartListGroupViewModel? _rootGroup;

    public string DuplicateLabel => IsReadOnly ? "Copy to edit" : "Duplicate";

    public void LoadSmartList(int smartListId)
    {
        _loadGeneration++;
        ApplyLoad(ReadLoad(smartListId), listChanged: true);
    }

    public async Task EnsureListLoadedAsync()
    {
        int generation = ++_loadGeneration;
        int? requested = _activeSmartListId;
        try
        {
            var load = await Task.Run(() => ReadLoad(requested)).ConfigureAwait(true);
            if (generation == _loadGeneration)
            {
                ApplyLoad(load, listChanged: _workingList?.Id != load.SmartListId);
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Smart Lists async load failed ({ex.GetType().Name}: {ex.Message}) - loading synchronously.");
            if (generation == _loadGeneration)
            {
                EnsureListLoaded();
            }
        }
    }

    public void EnsureListLoaded()
    {
        if (IsPluginList)
        {
            RefreshSidebar();
            return;
        }

        _loadGeneration++;
        ApplyLoad(ReadLoad(_activeSmartListId), listChanged: _workingList?.Id != _activeSmartListId);
    }

    public void RefreshSidebar()
    {
        _matcher = new SmartListMatcher();
        _cards.Clear();
        _stored = ReadStored();
        RebuildSummaries();
        if (_workingList is not null && !IsPluginList)
        {
            RefreshResults(listChanged: false);
        }
    }

    private sealed record SmartLoad(int? SmartListId, SmartListMatcher Matcher, List<SmartList> Stored, IReadOnlyList<VirtualTagOption> VirtualTags);

    private static List<SmartList> ReadStored()
    {
        using var context = PaperbunkrDb.CreateContext();
        var ids = context.SmartLists.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).Select(s => s.Id).ToList();
        return ids.Select(id => SmartListTreeLoader.LoadWithTree(context, id)).OfType<SmartList>().ToList();
    }

    private static SmartLoad ReadLoad(int? requested)
    {
        var stored = ReadStored();
        if (requested is not int id || stored.All(s => s.Id != id))
        {
            requested = stored.OrderBy(s => s.IsSystem).ThenByDescending(s => s.IsPinned).ThenBy(s => s.SortOrder).Select(s => (int?)s.Id).FirstOrDefault();
        }

        using var context = PaperbunkrDb.CreateContext();
        var virtualTags = context.VirtualTagDefinitions
            .Where(t => t.IsEnabled)
            .OrderBy(t => t.SortOrder)
            .Select(t => new VirtualTagOption(t.Id, t.Name))
            .ToList();

        var matcher = new SmartListMatcher();
        var union = stored.Where(s => s.TargetKind == SmartListTargetKind.Issue).SelectMany(s => SmartListQueryBuilder.Flatten(s.RootGroup)).ToList();
        matcher.IssueSnapshot(union);
        return new SmartLoad(requested, matcher, stored, virtualTags);
    }

    private void ApplyLoad(SmartLoad load, bool listChanged)
    {
        _matcher = load.Matcher;
        _cards.Clear();
        _stored = load.Stored;
        _virtualTagOptions = load.VirtualTags;

        var stored = _stored.FirstOrDefault(s => s.Id == load.SmartListId);
        if (stored is null)
        {
            _workingList = null;
            RootGroup = null;
            IsPluginList = false;
            ListName = string.Empty;
            RebuildSummaries();
            ClearResults();
            return;
        }

        _activeSmartListId = stored.Id;
        _activePluginListId = null;
        IsPluginList = false;
        _workingList = _drafts.TryGetValue(stored.Id, out var draft) ? draft : Copy(stored);

        IsReadOnly = stored.IsSystem;
        ListName = _workingList.Name;
        ListBrush = SeriesCardSample.CoverBrushFor(stored.Name);
        Eyebrow = $"{GroupNameOf(stored)} · {KindNoun(stored.TargetKind)} list".ToUpperInvariant();

        if (listChanged)
        {
            ResetResultState(stored.TargetKind);
        }

        BuildRootGroup();
        UpdateDirty();
        RebuildSummaries();
        RefreshResults(listChanged);
        NotifyListStateChanged();
    }

    private void BuildRootGroup() =>
        RootGroup = new SmartListGroupViewModel(
            _workingList!.RootGroup,
            _workingList.TargetKind,
            onChanged: OnRulesEdited,
            isReadOnly: () => IsReadOnly,
            _virtualTagOptions,
            onRemove: null);

    private void NotifyListStateChanged()
    {
        OnPropertyChanged(nameof(HasList));
        OnPropertyChanged(nameof(IsListOpen));
        OnPropertyChanged(nameof(ShowRulesPanel));
        OnPropertyChanged(nameof(CanSaveList));
        OnPropertyChanged(nameof(CanDuplicateList));
        OnPropertyChanged(nameof(CanDeleteList));
        OnPropertyChanged(nameof(CanEditRules));
        OnPropertyChanged(nameof(IsPinned));
    }

    private static string KindNoun(SmartListTargetKind kind) => kind switch
    {
        SmartListTargetKind.Series => "Series",
        SmartListTargetKind.Novel => "Novel",
        _ => "Issue",
    };

    private static string GroupNameOf(SmartList list) =>
        !list.IsSystem ? "Yours" : MaintenanceListNames.Contains(list.Name) ? "Maintenance" : "Built in";

    private static string CountNounFor(SmartListTargetKind kind, int count) => kind switch
    {
        SmartListTargetKind.Series => "series",
        SmartListTargetKind.Novel => count == 1 ? "novel" : "novels",
        _ => count == 1 ? "issue" : "issues",
    };

    private void RebuildSummaries()
    {
        BuiltInLists.Clear();
        MaintenanceLists.Clear();
        CustomLists.Clear();
        SeriesLists.Clear();
        NovelLists.Clear();

        var all = new List<(SmartList Stored, SmartListSummary Summary)>();
        foreach (var stored in _stored)
        {
            var shown = _drafts.TryGetValue(stored.Id, out var draft) ? draft : stored;
            var ids = _matcher.Ids(shown.TargetKind, shown.RootGroup);
            var first = SortIds(shown.TargetKind, ids, DefaultSort(shown.TargetKind)).Take(3).ToList();
            var summary = new SmartListSummary
            {
                Id = stored.Id,
                Name = shown.Name,
                MatchCount = ids.Count,
                IsActive = !IsPluginList && stored.Id == _activeSmartListId,
                IsDirty = draft is not null,
                TargetKind = stored.TargetKind,
                IsSystem = stored.IsSystem,
                IsPinned = stored.IsPinned,
                ChipBrush = SeriesCardSample.CoverBrushFor(stored.Name),
                Description = Describe(shown),
                CountNoun = CountNounFor(stored.TargetKind, ids.Count),
                Covers = first,
            };
            all.Add((stored, summary));

            if (stored.TargetKind == SmartListTargetKind.Series)
            {
                SeriesLists.Add(summary);
            }
            else if (stored.TargetKind == SmartListTargetKind.Novel)
            {
                NovelLists.Add(summary);
            }
            else if (!stored.IsSystem)
            {
                CustomLists.Add(summary);
            }
            else if (MaintenanceListNames.Contains(stored.Name))
            {
                MaintenanceLists.Add(summary);
            }
            else
            {
                BuiltInLists.Add(summary);
            }
        }

        var plugins = PluginSummaries();
        PluginLists.Clear();
        foreach (var plugin in plugins)
        {
            PluginLists.Add(plugin);
        }

        var filtered = all.Where(a => KindFilter is null || a.Summary.TargetKind == KindFilter).ToList();
        var pluginShown = KindFilter is null or SmartListTargetKind.Issue ? plugins : [];

        RailLists.Clear();
        foreach (var item in filtered
                     .OrderByDescending(a => a.Summary.IsPinned)
                     .ThenBy(a => a.Stored.IsSystem)
                     .ThenBy(a => a.Stored.IsSystem && MaintenanceListNames.Contains(a.Stored.Name))
                     .ThenBy(a => a.Stored.SortOrder)
                     .Select(a => a.Summary)
                     .Concat(pluginShown))
        {
            RailLists.Add(item);
        }

        WallGroups.Clear();
        foreach (string groupName in new[] { "Yours", "Built in", "Maintenance" })
        {
            var lists = filtered.Where(a => GroupNameOf(a.Stored) == groupName)
                .OrderByDescending(a => a.Summary.IsPinned).ThenBy(a => a.Stored.SortOrder)
                .Select(a => a.Summary).ToList();
            if (groupName == "Yours")
            {
                WallGroups.Add(new SmartWallGroup { Title = groupName, Lists = lists, Tiles = [.. lists, new SmartListSummary { IsNewTile = true }] });
            }
            else if (lists.Count > 0)
            {
                WallGroups.Add(new SmartWallGroup { Title = groupName, Lists = lists, Tiles = lists });
            }
        }

        if (pluginShown.Count > 0)
        {
            WallGroups.Add(new SmartWallGroup { Title = "Plugins", Lists = pluginShown, Tiles = pluginShown });
        }
    }

    private SmartListSummary? ActiveSummary =>
        RailLists.FirstOrDefault(s => s.IsActive);

    [RelayCommand]
    private void SetKind(string? kind)
    {
        KindFilter = Enum.TryParse(kind, out SmartListTargetKind parsed) ? parsed : null;
        if (!IsWallOpen && KindFilter is { } wanted && _workingList is not null && _workingList.TargetKind != wanted)
        {
            var first = _stored.Where(s => s.TargetKind == wanted)
                .OrderByDescending(s => s.IsPinned).ThenBy(s => s.IsSystem).ThenBy(s => s.SortOrder).FirstOrDefault();
            if (first is not null)
            {
                LoadSmartList(first.Id);
                return;
            }

            IsWallOpen = true;
        }

        RebuildSummaries();
    }

    [RelayCommand]
    private void ToggleWall()
    {
        ClearSelection();
        IsWallOpen = !IsWallOpen;
        if (IsWallOpen)
        {
            RebuildSummaries();
        }
    }

    [RelayCommand]
    private async Task SelectList(SmartListSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        if (summary.IsNewTile)
        {
            OpenGallery();
            return;
        }

        IsWallOpen = false;
        if (summary.Id < 0)
        {
            await LoadPluginListAsync(summary.Id);
            return;
        }

        if (KindFilter is { } kind && summary.TargetKind != kind)
        {
            KindFilter = null;
        }

        LoadSmartList(summary.Id);
    }

    public Task StepList(int delta)
    {
        if (RailLists.Count == 0)
        {
            return Task.CompletedTask;
        }

        int index = RailLists.ToList().FindIndex(s => s.IsActive);
        int next = index < 0 ? 0 : (index + delta + RailLists.Count) % RailLists.Count;
        return SelectListCommand.ExecuteAsync(RailLists[next]);
    }

    [RelayCommand]
    private void ToggleRules()
    {
        if (_workingList is not null && !IsPluginList)
        {
            IsWallOpen = false;
            IsRulesOpen = !IsRulesOpen;
        }
    }

    [RelayCommand]
    private void CloseRules() => IsRulesOpen = false;
}
