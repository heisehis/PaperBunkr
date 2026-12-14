using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class DetailScreenViewModel : ViewModelBase, IDetailHeaderSource
{
    public DetailScreenViewModel(Action goBack, Action<int> goToReader, Action<int> goToProperties, Action<IReadOnlyList<int>> goToBulkProperties, Action<int>? goDetailForSeries = null, Action<string>? goLibraryWithSearch = null, Action<int>? onQuickRate = null, Action<int>? goLibraryWithCollection = null, Action<int>? enqueueMetadataWriteBack = null, ITrackerAutoSyncService? trackerAutoSync = null)
    {
        _goBack = goBack;
        _goToReader = goToReader;
        _goToProperties = goToProperties;
        _goToBulkProperties = goToBulkProperties;
        _goDetailForSeries = goDetailForSeries ?? (_ => { });
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack;
        CoverBrush = SeriesCardSample.Gradient("#442a1c", "#c9803f");
        Tabs = new DetailTabsViewModel(goToProperties, goToBulkProperties, RefreshForSelection, onQuickRate, _goDetailForSeries, goToReader, goLibraryWithCollection, goLibraryWithSearch, trackerAutoSync, ReloadCurrentSeries);
        Band = new DetailBandViewModel(goLibraryWithSearch, () => Tabs.GoDetailsCommand.Execute(null), ReweightTag);
        _trackerAutoSync = trackerAutoSync ?? NoOpTrackerAutoSyncService.Instance;
        InitializeStage(onQuickRate);
    }

    private readonly Action _goBack;
    private readonly Action<int> _goToReader;
    private readonly Action<int> _goToProperties;
    private readonly Action<IReadOnlyList<int>> _goToBulkProperties;
    private readonly Action<int> _goDetailForSeries;
    private readonly Action<int>? _enqueueMetadataWriteBack;
    private readonly ITrackerAutoSyncService _trackerAutoSync;
    private int? _continueIssueId;
    private int? _focusedIssueId;
    private string _focusedIssueLabel = "Read Issue";
    private int? _coverIssueId;
    private int? _seriesId;

    public void SetReadingIssueId(int? issueId) => Tabs.SetReadingIssueId(issueId);
    private bool _isLoadingSeries;
    private Bitmap? _seriesCoverImage;
    private Bitmap? _seriesBackdrop;
    private string _seriesSummary = string.Empty;
    private string _seriesMetaLine = string.Empty;

    public DetailTabsViewModel Tabs { get; }
    public DetailBandViewModel Band { get; }

    [ObservableProperty]
    private Bitmap? _backdropImage;

    [ObservableProperty]
    private string _metaLine = string.Empty;

    public string HeaderTitle => _focusedTitle ?? SeriesTitle;
    string? IDetailHeaderSource.SecondaryTitle => null;
    DetailHeroProgress? IDetailHeaderSource.TrackerProgress => null;
    string? IDetailHeaderSource.SharedElementKey => _seriesId is int seriesId ? $"series-cover:{seriesId}" : null;

    private string? _readingStatus;
    private ReadingStatusPickerViewModel? _readingStatusPicker;

    private SeriesMetaFields _seriesFields = SeriesMetaFields.Empty;
    private bool _seriesComplete;
    private string? _seriesStatusKind;
    private string _issueCountBadge = string.Empty;
    private string? _unreadBadge;
    private string? _issueSummaryLine;
    private DetailMetaBadgeGroup _metaBadges = new(System.Array.Empty<DetailMetaBadge>());

    string? IDetailHeaderSource.ReadingStatus => _readingStatus;
    ReadingStatusPickerViewModel? IDetailHeaderSource.ReadingStatusPicker => _readingStatusPicker;
    DetailMetaBadgeGroup IDetailHeaderSource.MetaBadges => _metaBadges;
    string? IDetailHeaderSource.IssueSummaryLine => _issueSummaryLine;

    private void RefreshSeriesAggregates(Series series)
    {
        _seriesFields = SeriesMetaFields.FromSeries(series);
        _seriesComplete = series.IsComplete;
        _seriesStatusKind = series.Status.ToString();
        int unread = series.Issues.Count(i => i.LastPageRead is null or 0);
        _issueCountBadge = $"{series.Issues.Count} issue{(series.Issues.Count == 1 ? "" : "s")}";
        _unreadBadge = unread > 0 ? $"{unread} unread" : null;
        _issueSummaryLine = _unreadBadge is null ? _issueCountBadge : $"{_issueCountBadge}  ·  {_unreadBadge}";
        OnPropertyChanged(nameof(IDetailHeaderSource.IssueSummaryLine));
    }

    private void RebuildMetaBadges(Issue? issue, bool issueFocused)
    {
        var f = _seriesFields;
        _metaBadges = new DetailMetaBadgeGroup(DetailMetaBadge.Build(
            f.Publisher, StatusLabel, _seriesComplete, f.Year,
            format:    issueFocused ? issue?.Format      : f.Format,
            ageRating: issueFocused ? issue?.AgeRating   : f.AgeRating,
            languageIso: issueFocused ? issue?.LanguageISO : f.LanguageIso,
            statusKind: _seriesStatusKind));
        OnPropertyChanged(nameof(IDetailHeaderSource.MetaBadges));
        OnPropertyChanged(nameof(IDetailHeaderSource.HasMetaBadges));
    }

    private void OnReadingStatusPicked()
    {
        _readingStatus = _readingStatusPicker?.CurrentValue;
        OnPropertyChanged(nameof(IDetailHeaderSource.ReadingStatus));
        Band.ReadingStatusValue = _readingStatus;
    }

    partial void OnSeriesTitleChanged(string value) => OnPropertyChanged(nameof(HeaderTitle));

    public IReadOnlyList<DetailHeroAction> Actions => new[]
    {
        _focusedIssueId is not null
            ? new DetailHeroAction(_focusedIssueLabel, ReadFocusedIssueCommand, IsPrimary: true, IsEnabled: true, Icon: Symbol.Play)
            : new DetailHeroAction(ContinueLabel, ContinueCommand, IsPrimary: true, IsEnabled: _continueIssueId is not null, Icon: Symbol.Play),
        new DetailHeroAction(EditButtonLabel, EditCommand, IsEnabled: CanEdit, Icon: Symbol.Edit),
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

    public ContentType[] ContentTypeOptions { get; } = Enum.GetValues<ContentType>();

    public string SelectedContentTypeText
    {
        get => SelectedContentType.ToString();
        set { if (Enum.TryParse<ContentType>(value, out var parsed)) SelectedContentType = parsed; }
    }

    public string[] ContentTypeNames { get; } = Enum.GetNames<ContentType>();

    [ObservableProperty]
    private IBrush _coverBrush;

    [ObservableProperty]
    private Bitmap? _coverImage;

    [ObservableProperty]
    private string _seriesTitle = string.Empty;

    [ObservableProperty]
    private string _coverTitle = string.Empty;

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
    private string _issueCountLabel = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private string _continueLabel = "Start Reading";

    public void LoadSeries(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var series = context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals)
            .Include(s => s.Issues).ThenInclude(i => i.Tags)
            .AsSplitQuery()
            .FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        IsRemoteSeries = series.RemoteSourceId is not null;

        _isLoadingSeries = true;
        _seriesId = seriesId;
        OnPropertyChanged(nameof(IDetailHeaderSource.SharedElementKey));
        _focusedIssueId = null;

        var card = SeriesCardSample.FromSeries(series);
        CoverBrush = card.CoverBrush;
        _coverIssueId = card.CoverIssueId;
        var seriesCover = card.CoverKey is string coverKey ? CoverImageCache.Get(coverKey) : null;
        CoverImage = seriesCover;
        _seriesCoverImage = seriesCover;
        _seriesBackdrop = seriesCover is not null ? BackdropBlurRenderer.Render(seriesCover, new PixelSize(1600, 680)) : null;
        BackdropImage = _seriesBackdrop;
        SeriesTitle = series.Name;
        CoverTitle = series.Name.ToUpperInvariant();
        SelectedContentType = series.ContentType;
        RefreshContentTypeUndo(series);
        StatusLabel = series.IsComplete ? "Complete" : "Ongoing";
        _readingStatus = series.ReadingStatus == Data.Entities.ReadingStatus.Unknown ? null : series.ReadingStatus.ToString();
        OnPropertyChanged(nameof(IDetailHeaderSource.ReadingStatus));
        _readingStatusPicker = new ReadingStatusPickerViewModel(seriesId, onChanged: OnReadingStatusPicked);
        OnPropertyChanged(nameof(IDetailHeaderSource.ReadingStatusPicker));
        Band.ReadingStatusPicker = _readingStatusPicker;
        IssueCountLabel = series.Issues.Count == 1 ? "1 Issue" : $"{series.Issues.Count} Issues";
        _seriesSummary = string.IsNullOrWhiteSpace(series.Summary) ? "No summary available." : series.Summary;
        Summary = _seriesSummary;

        int unread = series.Issues.Count(i => i.LastPageRead is null or 0);
        RefreshSeriesAggregates(series);
        string publisher = _seriesFields.Publisher ?? string.Empty;
        _seriesMetaLine = string.Join("  ·  ", new[]
        {
            publisher,
            StatusLabel,
            _issueCountBadge,
            unread > 0 ? $"{unread} unread" : string.Empty,
            TimeLeftFormatter.ToFinishSeries(LoadReadingPace().TimeToFinishSeries(series.Issues)) ?? string.Empty,
        }.Where(s => s.Length > 0));
        MetaLine = _seriesMetaLine;
        Band.StatusText = StatusLabel;
        Band.PublisherText = publisher;
        Band.YearText = _seriesFields.Year ?? string.Empty;
        Band.Summary = _seriesSummary;
        Band.IsSynopsisExpanded = false;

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
            ? "No Issues"
            : isReread
                ? $"Re-read — Issue #{continueIssue.EffectiveNumber()}"
                : $"Continue — Issue #{continueIssue.EffectiveNumber()}";

        var enabledVirtualTags = context.VirtualTagDefinitions.Where(t => t.IsEnabled).OrderBy(t => t.SortOrder).ToList();

        Tabs.LoadSeries(series);
        Band.LoadSeries(series, enabledVirtualTags);
        UpdateBandIssueMarks(series.Issues.FirstOrDefault(i => i.Id == _coverIssueId) ?? series.Issues.FirstOrDefault());

        _isLoadingSeries = false;
        RaiseEditStateChanged();
        LoadStage(series);
    }

    public void ReloadCurrentSeries()
    {
        if (_seriesId is int seriesId)
        {
            LoadSeries(seriesId);
        }
    }

    private void ReweightTag(int issueId, IssueTagField field, string value, IssueTagWeight weight)
    {
        using var context = PaperbunkrDb.CreateContext();
        var tag = context.Issues.Where(i => i.Id == issueId).SelectMany(i => i.Tags)
            .FirstOrDefault(t => t.Field == field && t.Value == value);
        if (tag is null)
        {
            return;
        }

        tag.Weight = weight;
        context.SaveChanges();

        _enqueueMetadataWriteBack?.Invoke(issueId);
    }

    private void RefreshForSelection()
    {
        if (_isLoadingSeries || _seriesId is not int seriesId)
        {
            return;
        }

        int? wanted = Tabs.SelectedIssueIds.Count == 1 ? Tabs.SelectedIssueIds.Single() : null;
        if (Tabs.IsSelectionOnlyChange && wanted == _focusedIssueId)
        {
            RaiseEditStateChanged();
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var enabledVirtualTags = context.VirtualTagDefinitions.Where(t => t.IsEnabled).OrderBy(t => t.SortOrder).ToList();

        if (Tabs.SelectedIssueIds.Count == 1)
        {
            int issueId = Tabs.SelectedIssueIds.Single();
            var issue = context.Issues.Include(i => i.Series).ThenInclude(s => s!.Issues)
                .Include(i => i.MetadataProposals).Include(i => i.Tags).FirstOrDefault(i => i.Id == issueId);
            if (issue is null)
            {
                return;
            }

            if (issue.Series is not null)
            {
                RefreshSeriesAggregates(issue.Series);
            }

            _focusedIssueId = issue.Id;
            _focusedIssueLabel = FocusedIssueLabelFor(issue);

            var issueCover = CoverImageCache.Get(issue.Id, issue.FilePath, issue.FileSize);
            CoverImage = issueCover;
            BackdropImage = issueCover is not null ? IssueBackdrop(issue.Id, issueCover) : _seriesBackdrop;
            Summary = string.IsNullOrWhiteSpace(issue.Summary) ? "No summary available." : issue.Summary;
            MetaLine = string.Join("  ·  ", new[]
            {
                issue.EffectiveNumber() is { Length: > 0 } n ? $"Issue #{n}" : string.Empty,
                string.IsNullOrWhiteSpace(issue.StoryArc) ? string.Empty : issue.StoryArc!,
                issue.ReleasedTime is { } rt ? rt.ToString("MMM yyyy") : string.Empty,
                TimeLeftFormatter.Left(LoadReadingPace().TimeLeftInIssue(issue)) ?? string.Empty,
            }.Where(s => s.Length > 0));
            Band.Summary = Summary;
            Band.IsSynopsisExpanded = false;
            Band.LoadIssue(issue, enabledVirtualTags);
            UpdateBandIssueMarks(issue, issueFocused: true);
            RefreshStageFocus(issue);
        }
        else
        {
            var series = context.Series.Include(s => s.Issues).ThenInclude(i => i.Tags).FirstOrDefault(s => s.Id == seriesId);
            if (series is null)
            {
                return;
            }

            _focusedIssueId = null;
            RefreshSeriesAggregates(series);

            CoverImage = _seriesCoverImage;
            BackdropImage = _seriesBackdrop;
            Summary = _seriesSummary;
            MetaLine = _seriesMetaLine;
            Band.Summary = _seriesSummary;
            Band.IsSynopsisExpanded = false;
            Band.LoadSeries(series, enabledVirtualTags);
            UpdateBandIssueMarks(series.Issues.FirstOrDefault(i => i.Id == _coverIssueId) ?? series.Issues.FirstOrDefault());
            var owned = series.Issues.Where(i => !i.IsPlaceholder).ToList();
            int read = owned.Count(i => i.HasBeenRead());
            _allRead = owned.Count > 0 && read == owned.Count;
            Stage.SetProgress(read, owned.Count);
            RefreshStageFocus(null);
        }

        RaiseEditStateChanged();
    }

    private void UpdateBandIssueMarks(Issue? issue, bool issueFocused = false)
    {
        Band.FormatText = issue?.Format ?? string.Empty;
        Band.AgeRatingText = issue?.AgeRating ?? string.Empty;
        Band.SetSpecialMarks(issue);
        RebuildMetaBadges(issue, issueFocused);
    }

    private readonly List<(int IssueId, Bitmap Source, Bitmap? Blurred)> _issueBackdrops = new();

    private Bitmap? IssueBackdrop(int issueId, Bitmap cover)
    {
        int hit = _issueBackdrops.FindIndex(b => b.IssueId == issueId && ReferenceEquals(b.Source, cover));
        if (hit >= 0)
        {
            var cached = _issueBackdrops[hit];
            _issueBackdrops.RemoveAt(hit);
            _issueBackdrops.Add(cached);
            return cached.Blurred;
        }

        var blurred = BackdropBlurRenderer.Render(cover, new PixelSize(1600, 680));
        _issueBackdrops.Add((issueId, cover, blurred));
        if (_issueBackdrops.Count > 6)
        {
            _issueBackdrops.RemoveAt(0);
        }

        return blurred;
    }

    private void RaiseEditStateChanged()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(EditButtonLabel));
        OnPropertyChanged(nameof(Actions));
    }

    public bool IsRemoteSeries { get; private set; }

    public bool CanEdit => !IsRemoteSeries && Tabs.SelectedIssueIds.Count > 0;

    public string EditButtonLabel => Tabs.SelectedIssueIds.Count switch
    {
        0 => "Edit",
        1 => "Edit Issue",
        int n => $"Edit {n} Issues",
    };

    [RelayCommand]
    private void Edit()
    {
        var ids = Tabs.SelectedIssueIds.ToList();
        if (ids.Count == 1)
        {
            _goToProperties(ids[0]);
        }
        else if (ids.Count > 1)
        {
            _goToBulkProperties(ids);
        }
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

    [RelayCommand]
    private void ReadFocusedIssue()
    {
        if (_focusedIssueId is int issueId)
        {
            _goToReader(issueId);
        }
    }

    private static ReadingPace LoadReadingPace()
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            return ReadingPaceResolver.Load(context);
        }
        catch (Exception)
        {
            return ReadingPace.Unknown;
        }
    }

    private static string FocusedIssueLabelFor(Issue issue)
    {
        bool inProgress = !issue.HasBeenRead() && issue.LastPageRead is int lpr && lpr > 0
            && issue.PageCount is int pc && pc > 0 && lpr < pc;
        string verb = inProgress ? "Continue" : issue.HasBeenRead() ? "Re-read" : "Read";
        string? number = issue.EffectiveNumber();
        return string.IsNullOrWhiteSpace(number) ? $"{verb} Issue" : $"{verb} — Issue #{number}";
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
}
