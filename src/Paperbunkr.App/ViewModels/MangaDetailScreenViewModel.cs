using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class MangaDetailScreenViewModel : ViewModelBase, IDetailHeaderSource, IContextMenuProvider, IListLayoutHost
{
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new MangaDetailContextMenuBuilder(this).Build(target);

    public MangaDetailScreenViewModel(Action goBack, Action<int> goToReader, Action<int> goToProperties, Action<IReadOnlyList<int>> goToBulkProperties, Action<int>? goDetailForSeries = null, Action<string>? goLibraryWithSearch = null, Action<int>? goLibraryWithCollection = null, Action<int>? enqueueMetadataWriteBack = null, ITrackerAutoSyncService? trackerAutoSync = null, Action<int>? editSeries = null)
    {
        _editSeries = editSeries;
        _trackerAutoSync = trackerAutoSync ?? NoOpTrackerAutoSyncService.Instance;
        _goBack = goBack;
        _goToReader = goToReader;
        _goToProperties = goToProperties;
        _goToBulkProperties = goToBulkProperties;
        _goDetailForSeries = goDetailForSeries ?? (_ => { });
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack;
        Tabs = new DetailTabsViewModel(goToProperties, goToBulkProperties, navigateToSeries: _goDetailForSeries, openInReader: goToReader, navigateToCollection: goLibraryWithCollection, goLibraryWithSearch: goLibraryWithSearch, trackerAutoSync: trackerAutoSync, onSeriesCoverChanged: ReloadCurrentSeries) { ShowIssuesTab = false, ShowTabStrip = false, IsMangaDetailHost = true };
        Tabs.SeriesMetadataLinked = EnqueueDirtyChapters;
        Tabs.ReadingModeChanged = mode => ReadingModeBadge = ReadingModeCatalog.BadgeFor(mode);
        Band = new DetailBandViewModel(goLibraryWithSearch, () => Tabs.GoDetailsCommand.Execute(null));
        CoverBrush = SeriesCardSample.Gradient("#26333a", "#7aa7b8");
        Chapters = new ObservableCollection<ChapterRowSample>();
        ChapterGroups = new ObservableCollection<ChapterVolumeGroup>();
        ExternalLinks = new ObservableCollection<ExternalLinkSample>();
        InitializeStage();
    }

    private readonly Action _goBack;
    private readonly Action<int> _goToReader;
    private readonly Action<int> _goToProperties;
    private readonly Action<IReadOnlyList<int>> _goToBulkProperties;
    private readonly Action<int> _goDetailForSeries;
    private readonly Action<int>? _enqueueMetadataWriteBack;
    private readonly Action<int>? _editSeries;
    private int? _seriesId;
    private int? _continueIssueId;
    private int? _coverIssueId;
    private readonly ITrackerAutoSyncService _trackerAutoSync;
    private bool _isLoadingSeries;
    private List<ChapterRowSample> _allChapters = new();
    private DetailListLayoutState _detailLayoutState = DetailListLayoutState.MangaDefault;

    private bool _seriesHasOwnLayout;
    private bool _applyingLayout;
    private IReadOnlyList<VirtualTagDefinition> _virtualTags = Array.Empty<VirtualTagDefinition>();

    public WorkspaceScreen LayoutScreen => WorkspaceScreen.MangaDetail;
    public string LayoutSelectionKey => _seriesHasOwnLayout && _seriesId is int id ? ListLayoutsViewModel.SeriesKey(id) : ListLayoutAssignment.DefaultKey;
    public bool UsesSingleDefault => true;
    public string CaptureLayoutJson() => DetailListLayoutStateJson.Serialize(_detailLayoutState);
    public string BuiltInDefaultLayoutJson => DetailListLayoutStateJson.Serialize(DetailListLayoutState.MangaDefault);
    public ListLayoutsViewModel ListLayouts { get; private set; } = null!;

    public ObservableCollection<DetailListHeaderCell> ChapterHeaderCells { get; } = new();

    public void InitializeListLayouts(ListLayoutService? service)
    {
        ListLayouts = new ListLayoutsViewModel(this, service, post: action => Avalonia.Threading.Dispatcher.UIThread.Post(action));
        ListLayouts.AssignmentsChanged += ReapplyLayoutForSeries;
        if (ListLayouts.Initialize() is { } json)
            ListLayouts.ApplyWithoutTracking(() => ApplyLayoutJson(json));
        ListLayouts.MarkApplied();
    }

    private void ReapplyLayoutForSeries()
    {
        if (ListLayouts is null)
        {
            return;
        }

        _seriesHasOwnLayout = _seriesId is int id && ListLayouts.HasAssignment(ListLayoutsViewModel.SeriesKey(id));
        if (ListLayouts.ResolveForSelection() is { } json)
        {
            ListLayouts.ApplyWithoutTracking(() => ApplyLayoutJson(json));
        }
    }

    public DetailListOptionsViewModel CreateDetailListOptions(Action close) =>
        DetailListOptionsViewModel.ForManga(_detailLayoutState, _virtualTags, state =>
        {
            ApplyState(state);
            ListLayouts.TrackChange();
        }, close, Tabs.HasCreatorRuns);

    public void ApplyLayoutJson(string json) => ApplyState(DetailListLayoutStateJson.Deserialize(json, manga: true));

    private void ApplyState(DetailListLayoutState state)
    {
        _detailLayoutState = state;
        _applyingLayout = true;
        try
        {
            ChapterSortBy = state.ChapterSortBy;
            ChapterSortDirection = state.ChapterSortDirection;
        }
        finally
        {
            _applyingLayout = false;
        }

        RenderChapters();
    }

    public void SetChapterColumnWidth(string field, double width)
    {
        var columns = (_detailLayoutState.ChapterColumns ?? DetailListLayoutState.MangaDefault.ChapterColumns!)
            .Select(c => c.Field == field ? c with { Width = width } : c).ToList();
        _detailLayoutState = DetailListLayoutStateJson.Normalize(_detailLayoutState with { ChapterColumns = columns }, manga: true);
        RenderChapters();
        ListLayouts?.TrackChange();
    }

    public void MoveChapterColumn(string field, string targetField)
    {
        _detailLayoutState = _detailLayoutState with
        {
            ChapterColumns = DetailColumnMoves.Move(_detailLayoutState.ChapterColumns ?? DetailListLayoutState.MangaDefault.ChapterColumns!, field, targetField),
        };
        RenderChapters();
        ListLayouts?.TrackChange();
    }

    public DetailTabsViewModel Tabs { get; }

    public IActivityService? ActivityCenter { get; set; }
    public DetailBandViewModel Band { get; }
    public ObservableCollection<ChapterRowSample> Chapters { get; }

    public ObservableCollection<ChapterVolumeGroup> ChapterGroups { get; }

    public MissingChaptersViewModel MissingChapters { get; } = new();

    [ObservableProperty]
    private IBrush _coverBrush;

    public string HeaderTitle => SeriesTitle;

    partial void OnSeriesTitleChanged(string value) => OnPropertyChanged(nameof(HeaderTitle));

    [ObservableProperty]
    private string? _secondaryTitle;

    [ObservableProperty]
    private string _metaLine = string.Empty;

    DetailHeroProgress? IDetailHeaderSource.TrackerProgress => null;
    string? IDetailHeaderSource.SharedElementKey => _seriesId is int seriesId ? $"series-cover:{seriesId}" : null;

    private string? _readingStatus;
    private ReadingStatusPickerViewModel? _readingStatusPicker;
    private DetailMetaBadgeGroup _metaBadges = new(System.Array.Empty<DetailMetaBadge>());
    private string? _issueSummaryLine;
    string? IDetailHeaderSource.ReadingStatus => _readingStatus;
    ReadingStatusPickerViewModel? IDetailHeaderSource.ReadingStatusPicker => _readingStatusPicker;
    DetailMetaBadgeGroup IDetailHeaderSource.MetaBadges => _metaBadges;
    string? IDetailHeaderSource.IssueSummaryLine => _issueSummaryLine;

    private void OnReadingStatusPicked()
    {
        _readingStatus = _readingStatusPicker?.CurrentValue;
        OnPropertyChanged(nameof(IDetailHeaderSource.ReadingStatus));
        Band.ReadingStatusValue = _readingStatus;
    }

    public IReadOnlyList<DetailHeroAction> Actions => new[]
    {
        new DetailHeroAction(ContinueLabel, ContinueCommand, IsPrimary: true, IsEnabled: _continueIssueId is not null, Icon: Symbol.Play),
        new DetailHeroAction("Edit Series", EditSeriesCommand, IsEnabled: CanEdit, Icon: Symbol.Edit),
        new DetailHeroAction("Change Cover", Command: null, Icon: Symbol.Image, FlyoutContext: BuildCoverPickerViewModel()),
    }.Where(a => !IsRemoteSeries || a.Label != "Change Cover").ToArray();

    private CoverPickerViewModel? BuildCoverPickerViewModel() =>
        !IsRemoteSeries && _seriesId is int seriesId ? new CoverPickerViewModel(seriesId, ReloadCurrentSeries, FindMangaBakaCoverContext()) : null;

    private (ExternalMetadataProvider Provider, string ExternalId)? FindMangaBakaCoverContext()
    {
        if (_seriesId is not int seriesId)
        {
            return null;
        }

        using var context = PaperbunkrDb.CreateContext();
        var link = ExternalMetadataResolver.GetExternalIds(context, seriesId)
            .FirstOrDefault(e => e.Provider == ExternalMetadataProvider.MangaBaka);

        return link is null ? null : (link.Provider, link.ExternalId);
    }

    public ObservableCollection<ExternalLinkSample> ExternalLinks { get; }

    public bool HasExternalLinks => ExternalLinks.Count > 0;

    public ContentType[] ContentTypeOptions { get; } = Enum.GetValues<ContentType>();

    public string SelectedContentTypeText
    {
        get => SelectedContentType.ToString();
        set { if (Enum.TryParse<ContentType>(value, out var parsed)) SelectedContentType = parsed; }
    }

    public string[] ContentTypeNames { get; } = Enum.GetNames<ContentType>();

    [ObservableProperty]
    private Bitmap? _coverImage;

    [ObservableProperty]
    private Bitmap? _backdropImage;

    [ObservableProperty]
    private string _seriesTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedContentTypeText))]
    private ContentType _selectedContentType;

    partial void OnSelectedContentTypeChanged(ContentType value)
    {
        if (_isLoadingSeries || _seriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Find(seriesId);
        if (series is null)
        {
            return;
        }

        SeriesContentTypeEditor.SetManual(series, value);
        context.SaveChanges();

        if (_enqueueMetadataWriteBack is not null)
        {
            foreach (int issueId in context.Issues.Where(i => i.SeriesId == seriesId).Select(i => i.Id).ToList())
            {
                _enqueueMetadataWriteBack(issueId);
            }
        }

        _goDetailForSeries(seriesId);
    }

    [ObservableProperty]
    private bool _canUndoContentType;

    [ObservableProperty]
    private string _undoContentTypeLabel = string.Empty;

    private void RefreshContentTypeUndo(Series series)
    {
        CanUndoContentType = series.ContentTypeSource == ContentTypeSource.Provider && !series.ContentTypeLocked && series.PreviousContentType is not null;
        UndoContentTypeLabel = CanUndoContentType ? $"Auto-classified: was {series.PreviousContentType}" : string.Empty;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void UndoContentType()
    {
        if (_seriesId is not int seriesId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            var series = context.Series.Find(seriesId);
            if (series is null || !SeriesContentTypeEditor.Undo(series))
            {
                return;
            }

            context.SaveChanges();
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() => _goDetailForSeries(seriesId));
    }

    [ObservableProperty]
    private string _statusLabel = string.Empty;

    [ObservableProperty]
    private string? _statusAttribution;

    [ObservableProperty]
    private string _sourceLabel = "Unknown";

    [ObservableProperty]
    private string _readingModeBadge = "LTR";

    [ObservableProperty]
    private string _chapterCountBadge = string.Empty;

    [ObservableProperty]
    private string _volumeCountBadge = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private string? _summaryAttribution;

    [ObservableProperty]
    private bool _isSynopsisExpanded;

    public string SynopsisToggleLabel => IsSynopsisExpanded ? "Show less ▲" : "Show more ▼";

    partial void OnIsSynopsisExpandedChanged(bool value) => OnPropertyChanged(nameof(SynopsisToggleLabel));

    [RelayCommand]
    private void ToggleSynopsis() => IsSynopsisExpanded = !IsSynopsisExpanded;

    [ObservableProperty]
    private string _continueLabel = "Start Reading";

    public bool IsRemoteSeries { get; private set; }

    [ObservableProperty]
    private bool _needsReview;

    public bool CanEdit => !IsRemoteSeries && _seriesId is not null && _editSeries is not null;

    [ObservableProperty]
    private ChapterListFilter _chapterFilter = ChapterListFilter.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChapterSortByNumber), nameof(IsChapterSortByDate))]
    private IssueListSortField _chapterSortBy = IssueListSortField.Number;

    public bool IsChapterSortByNumber => ChapterSortBy == IssueListSortField.Number;

    public bool IsChapterSortByDate => ChapterSortBy == IssueListSortField.Released;

    [ObservableProperty]
    private SortDirection _chapterSortDirection = SortDirection.Ascending;

    public Symbol ChapterSortDirectionSymbol =>
        ChapterSortDirection == SortDirection.Ascending ? Symbol.ArrowSortUp : Symbol.ArrowSortDown;

    public bool HasChapters => Chapters.Count > 0;

    partial void OnChapterFilterChanged(ChapterListFilter value) => RenderChapters();

    partial void OnChapterSortByChanged(IssueListSortField value) => OnChapterSortChanged();

    partial void OnChapterSortDirectionChanged(SortDirection value)
    {
        OnPropertyChanged(nameof(ChapterSortDirectionSymbol));
        OnChapterSortChanged();
    }

    private void OnChapterSortChanged()
    {
        if (_applyingLayout)
        {
            return;
        }

        _detailLayoutState = _detailLayoutState with
        {
            ChapterSortBy = ChapterSortBy,
            ChapterSortDirection = ChapterSortDirection,
            ChapterSortVirtualTagId = ChapterSortBy == IssueListSortField.VirtualTag ? _detailLayoutState.ChapterSortVirtualTagId : null,
        };
        RenderChapters();
        ListLayouts?.TrackChange();
    }

    [RelayCommand]
    private void SetChapterFilter(ChapterListFilter filter) => ChapterFilter = filter;

    [RelayCommand]
    private void SetChapterSortField(ChapterSortField field) =>
        ChapterSortBy = field == ChapterSortField.Date ? IssueListSortField.Released : IssueListSortField.Number;

    [RelayCommand]
    private void ToggleChapterSortDirection() =>
        ChapterSortDirection = ChapterSortDirection == SortDirection.Ascending ? SortDirection.Descending : SortDirection.Ascending;

    public void LoadSeries(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals)
            .Include(s => s.Issues).ThenInclude(i => i.Tags)
            .Include(s => s.MetadataProposals)
            .Include(s => s.Titles)
            .Include(s => s.Credits)
            .AsSplitQuery()
            .FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        IsRemoteSeries = series.RemoteSourceId is not null;

        NeedsReview = !IsRemoteSeries && series.CanonicalReviewVersion == 0
            && Paperbunkr.Data.Metadata.Manga.SeriesCanonicalSeeder.Seed(series, series.Issues).Candidates.Count > 0;

        _isLoadingSeries = true;
        _seriesId = seriesId;
        OnPropertyChanged(nameof(IDetailHeaderSource.SharedElementKey));

        var card = SeriesCardSample.FromSeries(series);
        _coverIssueId = card.CoverIssueId;
        CoverBrush = card.CoverBrush;
        CoverImage = card.CoverKey is string coverKey ? CoverImageCache.Get(coverKey) : null;
        BackdropImage = CoverImage is not null ? BackdropBlurRenderer.Render(CoverImage, new PixelSize(1600, 680)) : null;
        SeriesTitle = series.Name;
        SecondaryTitle = series.Titles
            .Where(t => t.Type is SeriesTitleType.Native or SeriesTitleType.Romanized)
            .Select(t => t.Value)
            .FirstOrDefault(v => !string.Equals(v, series.Name, StringComparison.OrdinalIgnoreCase));
        SelectedContentType = series.ContentType;
        RefreshContentTypeUndo(series);
        StatusLabel = series.Status switch
        {
            SeriesStatus.Ongoing => "Ongoing",
            SeriesStatus.Completed => "Completed",
            SeriesStatus.Cancelled => "Cancelled",
            SeriesStatus.Hiatus => "Hiatus",
            _ => "Unknown",
        };
        StatusAttribution = AttributionLabel(series, MetadataProposalField.Status);
        _readingStatus = series.ReadingStatus == ReadingStatus.Unknown ? null : series.ReadingStatus.ToString();
        OnPropertyChanged(nameof(IDetailHeaderSource.ReadingStatus));
        _readingStatusPicker = new ReadingStatusPickerViewModel(seriesId, onChanged: OnReadingStatusPicked);
        OnPropertyChanged(nameof(IDetailHeaderSource.ReadingStatusPicker));
        Band.ReadingStatusPicker = _readingStatusPicker;
        ReadingModeBadge = ReadingModeCatalog.BadgeFor(series.ReadingMode);
        Summary = string.IsNullOrWhiteSpace(series.Summary) ? "No summary available." : series.Summary;
        SummaryAttribution = AttributionLabel(series, MetadataProposalField.Summary);
        IsSynopsisExpanded = false;

        RefreshExternalLinks(context, seriesId);

        var distinctScanInfo = series.Issues
            .Select(i => i.ScanInformation)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        SourceLabel = distinctScanInfo.Count == 1 ? distinctScanInfo[0]! : "Unknown";

        var inProgress = series.Issues
            .Where(i => i.LastPageRead is > 0 && i.PageCount is > 0 && i.LastPageRead < i.PageCount && !i.HasBeenRead())
            .OrderByNumber()
            .FirstOrDefault();
        var nextUnread = series.Issues
            .Where(i => i.LastPageRead is null or 0 && !i.HasBeenRead())
            .OrderByNumber()
            .FirstOrDefault();
        var continueIssue = inProgress ?? nextUnread;
        bool isReread = continueIssue is null;
        continueIssue ??= series.Issues.OrderByNumber().FirstOrDefault();

        _continueIssueId = continueIssue?.Id;
        ContinueLabel = continueIssue is null
            ? "No Chapters"
            : isReread
                ? $"Re-read — {continueIssue.EffectiveNumber()}"
                : $"Continue — {continueIssue.EffectiveNumber()}";

        var enabledVirtualTags = context.VirtualTagDefinitions.Where(t => t.IsEnabled).OrderBy(t => t.SortOrder).ToList();
        _virtualTags = enabledVirtualTags;
        _allChapters = series.Issues.OrderByNumber().Select(issue => ToChapterRow(issue, series, enabledVirtualTags)).ToList();
        ChapterFilter = ChapterListFilter.All;

        bool ownLayout = ListLayouts is not null && ListLayouts.HasAssignment(ListLayoutsViewModel.SeriesKey(seriesId));
        if (ListLayouts is not null && (ownLayout || _seriesHasOwnLayout))
        {
            ReapplyLayoutForSeries();
        }
        else
        {
            RenderChapters();
        }
        MangaActiveTab = "chapters";

        ChapterCountBadge = _allChapters.Count == 1 ? "1 chapter" : $"{_allChapters.Count} chapters";
        int volumeCount = series.Issues.Select(i => i.EffectiveVolume()).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().Count();
        VolumeCountBadge = volumeCount switch
        {
            0 => string.Empty,
            1 => "1 volume",
            _ => $"{volumeCount} volumes",
        };

        Tabs.LoadSeries(series);
        MissingChapters.Load(seriesId);
        Band.LoadSeries(series, enabledVirtualTags);
        Band.StatusText = StatusLabel;
        Band.PublisherText = string.IsNullOrWhiteSpace(series.Publisher) ? string.Empty : series.Publisher!;
        Band.Summary = Summary;
        Band.IsSynopsisExpanded = false;

        var markIssue = series.Issues.FirstOrDefault(i => i.Id == _coverIssueId) ?? series.Issues.FirstOrDefault();
        Band.FormatText = markIssue?.Format ?? string.Empty;
        Band.AgeRatingText = markIssue?.AgeRating ?? string.Empty;
        Band.SetSpecialMarks(markIssue, SelectedContentTypeText);

        var f = SeriesMetaFields.FromSeries(series);
        _metaBadges = new DetailMetaBadgeGroup(DetailMetaBadge.Build(f.Publisher, StatusLabel,
            series.Status == SeriesStatus.Completed, f.Year, f.Format, f.AgeRating, f.LanguageIso,
            statusKind: series.Status.ToString()));

        int unreadChapters = _allChapters.Count(c => !c.IsRead);
        string? unreadBadge = unreadChapters > 0 ? $"{unreadChapters} unread" : null;
        _issueSummaryLine = unreadBadge is null ? ChapterCountBadge : $"{ChapterCountBadge}  ·  {unreadBadge}";
        OnPropertyChanged(nameof(IDetailHeaderSource.IssueSummaryLine));
        OnPropertyChanged(nameof(IDetailHeaderSource.MetaBadges));
        OnPropertyChanged(nameof(IDetailHeaderSource.HasMetaBadges));

        MetaLine = string.Join("  ·  ", new[]
        {
            StatusLabel,
            SourceLabel is "Unknown" ? string.Empty : SourceLabel,
            ReadingModeBadge,
            ChapterCountBadge,
        }.Where(s => !string.IsNullOrWhiteSpace(s)));

        _isLoadingSeries = false;
        OnPropertyChanged(nameof(CanEdit));
        EditSeriesCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(Actions));
        LoadStage(series);
    }

    private static ChapterRowSample ToChapterRow(Issue issue, Series series, IReadOnlyList<VirtualTagDefinition> virtualTags)
    {
        var date = issue.ReleasedTime ?? issue.AddedTime;
        bool read = issue.HasBeenRead();
        return new ChapterRowSample
        {
            Row = IssueListRow.FromIssue(issue, series, isSelected: null, virtualTags),
            Id = issue.Id,
            DisplayNumber = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
            NumberSortKey = issue.NumberSortKey(),
            Title = issue.EffectiveTitle(),
            Volume = issue.EffectiveVolume(),
            IsRead = read,
            IsNew = !read && date >= DateTime.Now.AddDays(-14),
            IsInProgress = issue.IsInProgress(),
            ReadPercentage = issue.ReadPercentage(),
            BookmarkCount = issue.Bookmarks.Count,
            IsMissing = issue.FileIsMissing,
            ScanInformation = issue.ScanInformation,
            Date = date,
            CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
            IsNextUp = false,
        };
    }

    private void RenderChapters()
    {
        IEnumerable<ChapterRowSample> filtered = ChapterFilter switch
        {
            ChapterListFilter.Unread => _allChapters.Where(c => !c.IsRead),
            ChapterListFilter.Bookmarked => _allChapters.Where(c => c.HasBookmark),
            ChapterListFilter.Missing => _allChapters.Where(c => c.IsMissing),
            _ => _allChapters,
        };

        var list = filtered.ToList();
        if (list.All(c => c.Row is not null))
        {
            var comparer = DetailLayoutRendering.Comparer(ChapterSortBy, _detailLayoutState.ChapterSortVirtualTagId, ChapterSortDirection, _virtualTags);
            list.Sort((a, b) => comparer(a.Row!, b.Row!));
        }
        else
        {
            list = (ChapterSortDirection == SortDirection.Ascending ? list.OrderBy(c => c.NumberSortKey) : list.OrderByDescending(c => c.NumberSortKey)).ToList();
        }

        Chapters.Clear();
        foreach (var row in list)
        {
            row.IsNextUp = row.Id == _continueIssueId;
            ConfigureChapterCells(row);
            Chapters.Add(row);
        }

        ChapterHeaderCells.Clear();
        foreach (var cell in DetailLayoutRendering.HeaderCells(_detailLayoutState.ChapterColumns ?? DetailListLayoutState.MangaDefault.ChapterColumns!, manga: true))
        {
            ChapterHeaderCells.Add(cell);
        }

        RebuildChapterGroups();
        OnPropertyChanged(nameof(HasChapters));
    }

    private void ConfigureChapterCells(ChapterRowSample row)
    {
        row.ListCells.Clear();
        var columns = _detailLayoutState.ChapterColumns ?? DetailListLayoutState.MangaDefault.ChapterColumns!;
        row.ShowProgressColumn = columns.Any(c => c.Field == DetailColumnKeys.Progress && c.Visible);
        foreach (var column in columns)
        {
            if (!column.Visible) continue;
            if (DetailLayoutRendering.CatalogCell(column, row.Row, manga: true) is { } catalogCell)
            {
                row.ListCells.Add(catalogCell);
                continue;
            }

            string text = column.Field switch
            {
                DetailColumnKeys.NewStatus => row.IsNew ? "NEW" : string.Empty,
                DetailColumnKeys.ReadStatus => row.ShowReadGlyph ? "Read" : row.IsInProgress ? $"{row.ReadPercentage:0}%" : string.Empty,
                DetailColumnKeys.Bookmark => row.HasBookmark ? "★" : string.Empty,
                DetailColumnKeys.Missing => row.IsMissing ? "Missing" : string.Empty,
                _ => row.IsInProgress ? $"{row.ReadPercentage:0}%" : string.Empty,
            };
            var kind = DetailColumnKeys.IsStatus(column.Field) ? DetailListFieldKind.Status : DetailListFieldKind.Text;
            row.ListCells.Add(new DetailListCell(column.Field, text, column.Width, kind, DetailColumnKeys.DisplayName(column.Field, manga: true)));
        }
    }

    private void RebuildChapterGroups()
    {
        BuildChapterGroups();
        FinishGroups();
    }

    private void BuildChapterGroups()
    {
        ChapterGroups.Clear();
        string groupBy = _detailLayoutState.ChapterGroupBy;
        if (groupBy is DetailGrouping.Arcs or DetailGrouping.CreatorRuns && _seriesId is int seriesId)
        {
            using var context = PaperbunkrDb.CreateContext();
            var issues = context.Issues.Include(i => i.MetadataProposals).Where(i => i.SeriesId == seriesId).ToList();
            var byId = Chapters.ToDictionary(c => c.Id);
            var used = new HashSet<int>();
            bool first = true;
            var credits = context.CreatorCredits.AsNoTracking().Include(c => c.Creator).Where(c => c.Issue!.SeriesId == seriesId).ToList();
            var sections = groupBy == DetailGrouping.CreatorRuns
                ? CreatorRunDetector.FindAll(issues, credits).Select(r => (Name: r.CreatorName, Subtitle: $"{r.Role} · {r.Range}", Issues: r.Issues))
                : SeriesArcDetector.Find(issues, ContentType.Manga).Select(a => (Name: a.Name, Subtitle: $"{a.Range} · {a.Source}", Issues: a.Issues));
            foreach (var arc in sections)
            {
                var members = arc.Issues.Where(i => byId.ContainsKey(i.Id)).ToList();
                if (members.Count == 0) continue;
                var ids = members.Select(i => i.Id).ToList();
                used.UnionWith(ids);
                var structure = new IssueRunGroup { Header = arc.Name, Subtitle = arc.Subtitle, IsFirstSection = first, ReadLabel = groupBy == DetailGrouping.CreatorRuns ? "Read this run" : "Read this arc",
                    TotalCount = members.Count, ReadCount = members.Count(i => i.HasBeenRead()),
                    ReadCommand = new RelayCommand(() =>
                    {
                        var next = members.FirstOrDefault(i => !i.FileIsMissing && !i.HasBeenRead()) ?? members.FirstOrDefault(i => !i.FileIsMissing);
                        if (next is not null) { if (Tabs.ReadQueue is { } read) read(next.Id, new Services.Reader.ReadingQueue(ids, arc.Name)); else _goToReader(next.Id); }
                    }),
                    SaveCommand = new RelayCommand(() => { using var db = PaperbunkrDb.CreateContext(); int id = OrderedIssueLists.Save(db, arc.Name, ids); Tabs.OpenReadingList?.Invoke(id); }) };
                ChapterGroups.Add(new ChapterVolumeGroup { VolumeLabel = arc.Name, Structure = structure, Chapters = ids.Select(id => byId[id]).ToList() });
                first = false;
            }
            var other = Chapters.Where(c => !used.Contains(c.Id)).ToList();
            if (other.Count > 0) ChapterGroups.Add(new ChapterVolumeGroup { VolumeLabel = "Other issues", Chapters = other });
            return;
        }
        if (groupBy == DetailGrouping.None)
        {
            if (Chapters.Count > 0)
            {
                ChapterGroups.Add(new ChapterVolumeGroup { VolumeLabel = "All chapters", Chapters = Chapters.ToList() });
            }

            return;
        }

        if (DetailLayoutRendering.Grouping(groupBy, _virtualTags) is { } grouping && Chapters.All(c => c.Row is not null))
        {
            foreach (var bucket in Chapters.GroupBy(c => grouping.GroupKey(c.Row!)).OrderBy(g => g.Key, Comparer<string>.Create(grouping.GroupOrder)))
            {
                ChapterGroups.Add(new ChapterVolumeGroup { VolumeLabel = bucket.Key, Chapters = bucket.ToList() });
            }

            return;
        }

        var ordered = Chapters
            .GroupBy(c => string.IsNullOrWhiteSpace(c.Volume) ? null : c.Volume!.Trim())
            .OrderBy(g => g.Key is null)
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var group in ordered)
        {
            ChapterGroups.Add(new ChapterVolumeGroup
            {
                VolumeLabel = group.Key is null ? "No volume" : $"Volume {group.Key}",
                Chapters = group.ToList(),
            });
        }
    }

    [ObservableProperty]
    private string _mangaActiveTab = "chapters";

    public bool IsChaptersTab => MangaActiveTab == "chapters";
    public bool IsRelatedTabActive => MangaActiveTab == "related";
    public bool IsDetailsTabActive => MangaActiveTab == "details";
    public bool IsSourcesTabActive => MangaActiveTab == "sources";
    public bool IsActivityTabActive => MangaActiveTab == "activity";

    partial void OnMangaActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsChaptersTab));
        OnPropertyChanged(nameof(IsRelatedTabActive));
        OnPropertyChanged(nameof(IsDetailsTabActive));
        OnPropertyChanged(nameof(IsSourcesTabActive));
        OnPropertyChanged(nameof(IsActivityTabActive));
    }

    [RelayCommand]
    private void GoChaptersTab() => MangaActiveTab = "chapters";

    [RelayCommand]
    private void GoRelatedTab()
    {
        MangaActiveTab = "related";
        Tabs.GoRelatedCommand.Execute(null);
    }

    [RelayCommand]
    private void GoDetailsTab()
    {
        MangaActiveTab = "details";
        Tabs.GoDetailsCommand.Execute(null);
    }

    [RelayCommand]
    private void GoSourcesTab()
    {
        MangaActiveTab = "sources";
        Tabs.GoSourcesCommand.Execute(null);
    }

    [RelayCommand]
    private void GoActivityTab()
    {
        MangaActiveTab = "activity";
        Tabs.GoActivityCommand.Execute(null);
    }

    [RelayCommand]
    private void GoBack() => _goBack();

    [RelayCommand]
    private void Continue()
    {
        if (_continueIssueId is int issueId)
        {
            _goToReader(issueId);
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void EditSeries()
    {
        if (_seriesId is int seriesId)
        {
            _editSeries?.Invoke(seriesId);
        }
    }

    [RelayCommand]
    private void OpenChapter(ChapterRowSample? row)
    {
        if (row is not null)
        {
            _goToReader(row.Id);
        }
    }

    [RelayCommand]
    private void EditChapterProperties(ChapterRowSample? row)
    {
        if (row is not null)
        {
            _goToProperties(row.Id);
        }
    }

    [RelayCommand]
    private void RevealChapter(ChapterRowSample? row)
    {
        if (row is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Find(row.Id);
        if (issue is not null)
        {
            RevealInExplorerHelper.RevealIssue(issue, ActivityCenter);
        }
    }

    [RelayCommand]
    private void MarkChapterRead(ChapterRowSample? row) => MarkChapterReadState(row, IssueReadStateResolver.MarkAsRead);

    [RelayCommand]
    private void MarkChapterUnread(ChapterRowSample? row) => MarkChapterReadState(row, IssueReadStateResolver.MarkAsUnread);

    private void MarkChapterReadState(ChapterRowSample? row, Action<Issue> apply)
    {
        if (row is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(row.Id);
        if (issue is null)
        {
            return;
        }

        apply(issue);
        context.SaveChanges();
        ReloadCurrentSeries();

        if (apply == IssueReadStateResolver.MarkAsRead)
        {
            _ = _trackerAutoSync.OnIssuesMarkedReadAsync(new[] { issue.SeriesId });
        }
    }

    [RelayCommand]
    private async Task ChangeCoverAsync(int issueId)
    {
        string? path = await new FilePickerService().PickImageFileAsync("Choose Cover Image");
        if (path is null)
        {
            return;
        }

        if (new CoverThumbnailService().TrySetCustomCover(issueId, path))
        {
            ReloadCurrentSeries();
        }
    }

    [RelayCommand]
    private void ResetCover(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        string? filePath = context.Issues.Find(issueId)?.FilePath;
        new CoverThumbnailService().ResetCover(issueId, filePath);
        ReloadCurrentSeries();
    }

    [RelayCommand]
    private async Task ChangeSeriesCoverAsync()
    {
        if (_seriesId is not int seriesId) return;
        string? path = await new FilePickerService().PickImageFileAsync("Choose Series Cover Image");
        if (path is not null && new SeriesCoverService().TrySetCustomCover(seriesId, path)) ReloadCurrentSeries();
    }

    [RelayCommand]
    private async Task ChangeChapterCoverAsync(ChapterRowSample? row)
    {
        if (row is not null)
        {
            await ChangeCoverAsync(row.Id);
        }
    }

    [RelayCommand]
    private void ResetChapterCover(ChapterRowSample? row)
    {
        if (row is not null)
        {
            ResetCover(row.Id);
        }
    }

    private static string? AttributionLabel(Series series, MetadataProposalField field)
    {
        var latest = series.MetadataProposals
            .Where(p => p.Field == field && p.Status == MetadataProposalStatus.Accepted && p.ProviderKey is not null)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefault();
        return latest is null ? null : $"via {latest.ProviderKey}";
    }

    private void RefreshExternalLinks(PaperbunkrDbContext context, int seriesId)
    {
        ExternalLinks.Clear();
        foreach (var link in ExternalMetadataResolver.GetExternalIds(context, seriesId))
        {
            ExternalLinks.Add(new ExternalLinkSample
            {
                ProviderLabel = link.Provider.ToString(),
                ExternalId = link.ExternalId,
                Url = link.Url,
            });
        }

        OnPropertyChanged(nameof(HasExternalLinks));
    }

    private void EnqueueDirtyChapters(int seriesId)
    {
        if (_enqueueMetadataWriteBack is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        foreach (int issueId in context.Issues.AsNoTracking().Where(i => i.SeriesId == seriesId && i.EmbeddedDirty).Select(i => i.Id).ToList())
        {
            _enqueueMetadataWriteBack(issueId);
        }
    }

    public void ReloadCurrentSeries()
    {
        if (_seriesId is int seriesId)
        {
            LoadSeries(seriesId);
        }
    }
}
