using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public partial class BulkIssuePropertiesScreenViewModel : ViewModelBase
{
    private readonly Action _goBack;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Action<string, string>? _notify;
    private readonly Action<int>? _enqueueMetadataWriteBack;
    private List<int> _issueIds = new();
    private BulkFieldViewModel? _contentTypeField;
    private BulkFieldViewModel? _readingModeField;

    private static readonly BulkFieldDescriptor ReadingModeDescriptor = new(
        "Reading Direction", BulkFieldRegistry.Main, FieldKind.Enum, IsListField: false,
        i => i.Series?.ReadingMode.ToString() ?? nameof(ReadingMode.LeftToRight),
        (i, v) => { if (i.Series is { } series) series.ReadingMode = Enum.Parse<ReadingMode>(v ?? nameof(ReadingMode.LeftToRight)); },
        Options: [nameof(ReadingMode.LeftToRight), nameof(ReadingMode.RightToLeft)]);

    private readonly MetadataEditHistoryService _history;

    private Dictionary<int, Dictionary<string, string?>> _beforeSnapshots = new();

    public BulkIssuePropertiesScreenViewModel(Action goBack, Action<string, string>? notify = null, MetadataEditHistoryService? history = null, Action<int>? enqueueMetadataWriteBack = null)
        : this(goBack, PaperbunkrDb.CreateContext, notify, history, enqueueMetadataWriteBack)
    {
    }

    internal BulkIssuePropertiesScreenViewModel(Action goBack, Func<PaperbunkrDbContext> contextFactory, Action<string, string>? notify = null, MetadataEditHistoryService? history = null, Action<int>? enqueueMetadataWriteBack = null)
    {
        _goBack = goBack;
        _contextFactory = contextFactory;
        _notify = notify;
        _history = history ?? MetadataEditHistoryService.Shared;
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack;
    }

    public ObservableCollection<BulkFieldViewModel> MainFields { get; } = new();
    public ObservableCollection<BulkFieldViewModel> ArtistFields { get; } = new();
    public ObservableCollection<BulkFieldViewModel> PlotNotesFields { get; } = new();

    private IEnumerable<BulkFieldViewModel> AllFields => MainFields.Concat(ArtistFields).Concat(PlotNotesFields);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMainTab), nameof(IsArtistsTab), nameof(IsPlotTab), nameof(ShowMainGroup), nameof(ShowArtistsGroup), nameof(ShowPlotGroup))]
    private string _activeGroup = "main";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiltering), nameof(ShowMainGroup), nameof(ShowArtistsGroup), nameof(ShowPlotGroup), nameof(NoFieldMatches))]
    private string _fieldFilter = string.Empty;

    public bool IsMainTab => ActiveGroup == "main";

    public bool IsArtistsTab => ActiveGroup == "artists";

    public bool IsPlotTab => ActiveGroup == "plot";

    public bool IsFiltering => !string.IsNullOrWhiteSpace(FieldFilter);

    public bool ShowMainGroup => IsFiltering ? MainFields.Any(f => f.IsRowShown) : IsMainTab;

    public bool ShowArtistsGroup => IsFiltering ? ArtistFields.Any(f => f.IsRowShown) : IsArtistsTab;

    public bool ShowPlotGroup => IsFiltering ? PlotNotesFields.Any(f => f.IsRowShown) : IsPlotTab;

    public bool NoFieldMatches => IsFiltering && !AllFields.Any(f => f.IsRowShown);

    public int ChangeCount => AllFields.Count(f => f.IsStaged);

    public bool HasChanges => ChangeCount > 0;

    public string ChangeText => ChangeCount switch
    {
        0 => "Nothing to change yet",
        1 => "1 field will change",
        var n => $"{n} fields will change",
    };

    public string ApplyLabel => ChangeCount switch
    {
        0 => "Apply",
        1 => "Apply 1 change",
        var n => $"Apply {n} changes",
    };

    public int MainChangeCount => MainFields.Count(f => f.IsStaged);

    public int ArtistsChangeCount => ArtistFields.Count(f => f.IsStaged);

    public int PlotChangeCount => PlotNotesFields.Count(f => f.IsStaged);

    public bool HasMainChanges => MainChangeCount > 0;

    public bool HasArtistsChanges => ArtistsChangeCount > 0;

    public bool HasPlotChanges => PlotChangeCount > 0;

    [RelayCommand]
    private void ShowGroup(string? group) => ActiveGroup = group is "artists" or "plot" ? group : "main";

    [RelayCommand]
    private void ClearStaged()
    {
        foreach (var field in AllFields.Where(f => f.IsStaged))
        {
            field.IsStaged = false;
        }
    }

    partial void OnFieldFilterChanged(string value)
    {
        string needle = value?.Trim() ?? string.Empty;
        foreach (var field in AllFields)
        {
            field.MatchesFilter = needle.Length == 0 || field.Label.Contains(needle, StringComparison.OrdinalIgnoreCase);
        }

        OnPropertyChanged(nameof(ShowMainGroup));
        OnPropertyChanged(nameof(ShowArtistsGroup));
        OnPropertyChanged(nameof(ShowPlotGroup));
        OnPropertyChanged(nameof(NoFieldMatches));
    }

    private void RaiseChangeCounts()
    {
        OnPropertyChanged(nameof(ChangeCount));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(ChangeText));
        OnPropertyChanged(nameof(ApplyLabel));
        OnPropertyChanged(nameof(MainChangeCount));
        OnPropertyChanged(nameof(ArtistsChangeCount));
        OnPropertyChanged(nameof(PlotChangeCount));
        OnPropertyChanged(nameof(HasMainChanges));
        OnPropertyChanged(nameof(HasArtistsChanges));
        OnPropertyChanged(nameof(HasPlotChanges));
    }

    public bool HasUnsavedChanges() => AllFields.Any(f => f.IsStaged);

    [ObservableProperty]
    private string _headerLabel = string.Empty;

    private PluginHostService? _pluginHost;

    public bool HasPluginHost => _pluginHost is not null;

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
    }

    public IReadOnlyList<Command> EditorPluginCommands => _pluginHost?.GetEditorCommands().ToList() ?? new List<Command>();

    public bool HasEditorPluginCommands => EditorPluginCommands.Count > 0;

    [ObservableProperty]
    private bool _isEditorPluginMenuOpen;

    [RelayCommand]
    private void ToggleEditorPluginMenu() => IsEditorPluginMenuOpen = !IsEditorPluginMenuOpen;

    [RelayCommand]
    private async Task RunEditorPlugin(Command command)
    {
        Dispatcher.UIThread.Post(() => IsEditorPluginMenuOpen = false);
        if (_pluginHost is null || _issueIds.Count == 0)
        {
            return;
        }

        using var context = _contextFactory();
        var issues = context.Issues.Where(i => _issueIds.Contains(i.Id)).ToList();
        if (issues.Count == 0)
        {
            return;
        }

        await _pluginHost.RunEditorCommandAsync(command, issues);
    }

    public void Load(IReadOnlyList<int> issueIds)
    {
        _issueIds = issueIds.ToList();

        using var context = _contextFactory();
        var issues = context.Issues.Include(i => i.Series).Include(i => i.Tags).Where(i => _issueIds.Contains(i.Id)).ToList();
        if (issues.Count == 0)
        {
            return;
        }

        string seriesName = issues[0].Series?.Name ?? "Unknown Series";
        HeaderLabel = $"Editing {issues.Count} issues in {seriesName}";

        _beforeSnapshots = issues.ToDictionary(i => i.Id, MetadataEditHistoryService.CaptureSnapshot);

        MainFields.Clear();
        ArtistFields.Clear();
        PlotNotesFields.Clear();

        BulkFieldViewModel PopulateField(BulkFieldDescriptor descriptor)
        {
            var field = new BulkFieldViewModel(descriptor);

            if (descriptor.IsListField)
            {
                var tokenSets = issues.Select(i => ListFieldTokens.Parse(descriptor.Get(i))).ToList();
                var intersection = tokenSets.Aggregate((a, b) => new HashSet<string>(a.Intersect(b, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase));
                field.OriginalTokens = intersection;
                field.Value = ListFieldTokens.Join(intersection);
            }
            else
            {
                var values = issues.Select(descriptor.Get).ToList();
                bool allSame = values.All(v => string.Equals(v, values[0], StringComparison.Ordinal));
                field.Value = allSame ? (values[0] ?? string.Empty) : string.Empty;
            }

            field.IsStaged = false;
            return field;
        }

        foreach (var descriptor in BulkFieldRegistry.All)
        {
            var field = PopulateField(descriptor);

            var target = descriptor.Group switch
            {
                BulkFieldRegistry.Main => MainFields,
                BulkFieldRegistry.Artists => ArtistFields,
                _ => PlotNotesFields,
            };
            target.Add(field);

            if (descriptor.Label == BulkFieldRegistry.ContentTypeLabel)
            {
                _contentTypeField = field;
                field.PropertyChanged += OnContentTypeFieldPropertyChanged;

                _readingModeField = PopulateField(ReadingModeDescriptor);
                MainFields.Add(_readingModeField);
            }
        }

        _readingModeField!.IsRowVisible = ShowReadingModePicker;
        foreach (var tracked in AllFields)
        {
            tracked.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(BulkFieldViewModel.IsStaged))
                {
                    RaiseChangeCounts();
                }
            };
        }

        RaiseChangeCounts();
        OnPropertyChanged(nameof(ShowReadingModePicker));
        OnPropertyChanged(nameof(SeriesAffectedCount));
        OnPropertyChanged(nameof(HasSeriesAffected));

        VocabularyLoadTask = LoadVocabularyAsync();
    }

    internal Task? VocabularyLoadTask { get; private set; }

    private async Task LoadVocabularyAsync()
    {
        var vocab = await Task.Run(() =>
        {
            using var context = _contextFactory();
            return MetadataVocabularyService.Build(context);
        });

        foreach (var field in AllFields)
        {
            if (field.Descriptor.Vocab is { } vf)
            {
                field.SetVocabulary(vocab[vf]);
            }
        }
    }

    private static readonly string[] MangaFamily = [nameof(ContentType.Manga), nameof(ContentType.Manhua), nameof(ContentType.Manhwa)];

    public bool ShowReadingModePicker => _contentTypeField is not null && MangaFamily.Contains(_contentTypeField.Value);

    public int SeriesAffectedCount
    {
        get
        {
            using var context = _contextFactory();
            return context.Issues.Where(i => _issueIds.Contains(i.Id)).Select(i => i.SeriesId).Distinct().Count();
        }
    }

    public bool HasSeriesAffected => _contentTypeField?.IsStaged == true;

    private void OnContentTypeFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BulkFieldViewModel.Value))
        {
            _readingModeField!.IsRowVisible = ShowReadingModePicker;
            OnPropertyChanged(nameof(ShowReadingModePicker));

            if (ShowReadingModePicker && _readingModeField is { IsStaged: false })
            {
                _readingModeField.Value = nameof(ReadingMode.RightToLeft);
            }
        }
        else if (e.PropertyName == nameof(BulkFieldViewModel.IsStaged))
        {
            OnPropertyChanged(nameof(HasSeriesAffected));
            OnPropertyChanged(nameof(SeriesAffectedCount));
        }
    }

    [RelayCommand]
    private void Save()
    {
        using var context = _contextFactory();
        var issues = context.Issues.Include(i => i.Series).Include(i => i.Tags).Include(i => i.FieldOverrides).Where(i => _issueIds.Contains(i.Id)).ToList();
        var stagedFields = AllFields.Where(f => f.IsStaged).ToList();
        var identityBefore = ReadingListHealingCoordinator.Capture(context, issues.Select(i => i.Id));

        var writeBackBefore = issues.ToDictionary(i => i.Id, MetadataFileFieldSnapshot.Capture);

        foreach (var field in stagedFields)
        {
            if (field.Descriptor.IsListField)
            {
                var currentTokens = ListFieldTokens.Parse(field.Value);
                var added = new HashSet<string>(currentTokens.Except(field.OriginalTokens, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
                var removed = new HashSet<string>(field.OriginalTokens.Except(currentTokens, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);

                foreach (var issue in issues)
                {
                    string? before = field.Descriptor.Get(issue);
                    var issueTokens = ListFieldTokens.Parse(before);
                    issueTokens.ExceptWith(removed);
                    issueTokens.UnionWith(added);
                    string joined = ListFieldTokens.Join(issueTokens);
                    field.Descriptor.Set(issue, joined);
                }
            }
            else
            {
                foreach (var issue in issues)
                {
                    field.Descriptor.Set(issue, TemplateTokenCatalog.Expand(field.Value, issue));
                }
            }
        }

        if (stagedFields.Count > 0)
        {
            var inheritanceBySeries = new Dictionary<int, Paperbunkr.Data.Metadata.Manga.MangaSeriesInheritance?>();
            foreach (var issue in issues)
            {
                if (!inheritanceBySeries.TryGetValue(issue.SeriesId, out var inheritance))
                {
                    inheritanceBySeries[issue.SeriesId] = inheritance = Paperbunkr.Data.Metadata.Manga.MangaSeriesInheritance.Load(context, issue.SeriesId);
                }

                Paperbunkr.Data.Metadata.Manga.MangaChapterOverrides.SyncAfterEdit(issue, inheritance);
            }
        }

        context.SaveChanges();

        var identityAfter = ReadingListHealingCoordinator.Capture(context, issues.Select(i => i.Id));
        var healed = ReadingListHealingCoordinator.Recheck(_contextFactory, ReadingListHealingCoordinator.Changed(identityBefore, identityAfter));
        ReadingListHealingCoordinator.Report(healed);

        Paperbunkr.Data.Metadata.EntityIndexSync.SyncIssues(context, issues.Select(i => i.Id).ToList());

        if (stagedFields.Count > 0)
        {
            _history.Record($"Edited {issues.Count} issue{(issues.Count == 1 ? "" : "s")}",
                _beforeSnapshots, issues.ToDictionary(i => i.Id, MetadataEditHistoryService.CaptureSnapshot));
        }

        foreach (var issue in issues)
        {
            if (MetadataFileFieldSnapshot.Differ(writeBackBefore[issue.Id], MetadataFileFieldSnapshot.Capture(issue)))
            {
                _enqueueMetadataWriteBack?.Invoke(issue.Id);
            }
        }

        foreach (var field in stagedFields)
        {
            field.IsStaged = false;
        }

        _goBack();
    }

    [RelayCommand]
    private void Cancel() => _goBack();
}
