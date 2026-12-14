using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public enum ReaderPanelTab
{
    None,
    View,
    Image,
    Notes,
    Info,
}

public enum ReaderPageFilter
{
    All,
    Bookmarked,
    NotesAndClips,
    AdsAndDeleted,
}

public sealed record ReaderSwatch(string Value, string Name, IBrush Brush, bool IsSelected);

public sealed record ReaderShortcutRow(string Keys, string Label);

public partial class ReaderScreenViewModel : Paperbunkr.App.ContextMenus.IContextMenuHeadingProvider
{
    private ReaderPanelTab _lastSettingsTab = ReaderPanelTab.View;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPanelOpen), nameof(IsDrawerOpen), nameof(IsViewTab), nameof(IsImageTab), nameof(IsNotesTab), nameof(IsInfoTab), nameof(IsDockCompact))]
    private ReaderPanelTab _panelTab;

    public bool IsPanelOpen => PanelTab != ReaderPanelTab.None;

    public bool IsViewTab => PanelTab == ReaderPanelTab.View;

    public bool IsImageTab => PanelTab == ReaderPanelTab.Image;

    public bool IsNotesTab => PanelTab == ReaderPanelTab.Notes;

    public bool IsInfoTab => PanelTab == ReaderPanelTab.Info;

    public bool IsDrawerOpen
    {
        get => IsSettingsTab(PanelTab);
        set
        {
            if (value == IsDrawerOpen)
            {
                return;
            }

            PanelTab = value ? _lastSettingsTab : ReaderPanelTab.None;
        }
    }

    public bool IsDockCompact => IsPanelOpen || IsViewClusterCollapsed;

    partial void OnIsViewClusterCollapsedChanged(bool value) => OnPropertyChanged(nameof(IsDockCompact));

    partial void OnIsNotesSectionExpandedChanged(bool value)
    {
        if (value)
        {
            PanelTab = ReaderPanelTab.Notes;
        }
    }

    public Paperbunkr.App.ContextMenus.ContextMenuHeading? BuildContextMenuHeading(object? target)
    {
        if (target is not ReaderThumbnailSample sample)
        {
            return null;
        }

        string kind = sample.PageType switch
        {
            PageType.Cover => "Cover",
            PageType.Advertisement => "Advertisement",
            PageType.Deleted => "Deleted page",
            _ => "Story page",
        };
        return new Paperbunkr.App.ContextMenus.ContextMenuHeading(sample.CoverImage, sample.PageNumberText, kind);
    }

    private static bool IsSettingsTab(ReaderPanelTab tab) => tab is ReaderPanelTab.View or ReaderPanelTab.Image or ReaderPanelTab.Notes;

    partial void OnPanelTabChanged(ReaderPanelTab value)
    {
        if (IsSettingsTab(value))
        {
            _lastSettingsTab = value;
        }

        IsNotesSectionExpanded = value == ReaderPanelTab.Notes;
        if (value == ReaderPanelTab.Info && Info.Model is null)
        {
            PanelTab = ReaderPanelTab.None;
            return;
        }

        Info.IsOpen = value == ReaderPanelTab.Info;
        if (value == ReaderPanelTab.View)
        {
            RefreshBackgroundSwatches();
        }
    }

    public bool IsTopChromeVisible => IsPanelOpen || IsNavigateClusterVisible || IsActionsClusterVisible || IsContextStripVisible;

    public bool IsDockVisible => IsPanelOpen || IsViewClusterVisible || IsPageTurnClusterVisible;

    private void HookPanelToInfo()
    {
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ShowChrome) or nameof(PanelTab) or nameof(IsNavigateClusterVisible) or nameof(IsActionsClusterVisible)
                or nameof(IsViewClusterVisible) or nameof(IsPageTurnClusterVisible) or nameof(IsContextStripVisible)
                or nameof(IsContextStripHovered) or nameof(IsContextStripFlashing))
            {
                OnPropertyChanged(nameof(IsTopChromeVisible));
                OnPropertyChanged(nameof(IsDockVisible));
            }
        };
        CurrentPageIndexChanged += _ => OnPropertyChanged(nameof(CurrentPageCropMode));
        Info.PropertyChanged += (_, e) =>
        {
        if (e.PropertyName != nameof(ReaderInfoPanelViewModel.IsOpen))
        {
            return;
        }

        if (Info.IsOpen)
        {
            PanelTab = ReaderPanelTab.Info;
        }
        else if (PanelTab == ReaderPanelTab.Info)
        {
            PanelTab = ReaderPanelTab.None;
        }
        };
    }

    [RelayCommand]
    private void SetSinglePage()
    {
        if (IsDoublePageMode)
        {
            ToggleDoublePageMode();
        }
    }

    [RelayCommand]
    private void SetDoublePage()
    {
        if (!IsDoublePageMode)
        {
            ToggleDoublePageMode();
        }
    }

    [RelayCommand]
    private void ShowPanel(ReaderPanelTab tab) => PanelTab = PanelTab == tab ? ReaderPanelTab.None : tab;

    [RelayCommand]
    private void SelectPanelTab(ReaderPanelTab tab) => PanelTab = tab;

    [RelayCommand]
    private void ClosePanel() => PanelTab = ReaderPanelTab.None;

    [RelayCommand]
    private void ToggleSettingsPanel() => IsDrawerOpen = !IsDrawerOpen;

    public bool TryCloseOverlay()
    {
        if (IsClipMode)
        {
            IsClipMode = false;
        }
        else if (Palette.IsOpen)
        {
            Palette.Close();
        }
        else if (IsReportPickerOpen)
        {
            CancelReportPickerCommand.Execute(null);
        }
        else if (IsAllPagesOpen)
        {
            IsAllPagesOpen = false;
        }
        else if (IsShortcutListOpen)
        {
            IsShortcutListOpen = false;
        }
        else if (IsPanelOpen)
        {
            PanelTab = ReaderPanelTab.None;
        }
        else
        {
            return false;
        }

        return true;
    }

    [ObservableProperty]
    private bool _isAllPagesOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll), nameof(IsFilterBookmarked), nameof(IsFilterNotes), nameof(IsFilterAds))]
    private ReaderPageFilter _pageFilter;

    public bool IsFilterAll => PageFilter == ReaderPageFilter.All;

    public bool IsFilterBookmarked => PageFilter == ReaderPageFilter.Bookmarked;

    public bool IsFilterNotes => PageFilter == ReaderPageFilter.NotesAndClips;

    public bool IsFilterAds => PageFilter == ReaderPageFilter.AdsAndDeleted;

    public ObservableCollection<ReaderThumbnailSample> AllPageTiles { get; } = new();

    public bool HasNoPageTiles => AllPageTiles.Count == 0;

    public string AllPagesSummary
    {
        get
        {
            int bookmarks = _bookmarkedPages.Count;
            int notes = _notedPages.Count + _clips.Count;
            return $"{PageCount} {(PageCount == 1 ? "page" : "pages")} · {bookmarks} {(bookmarks == 1 ? "bookmark" : "bookmarks")} · {notes} {(notes == 1 ? "note or clip" : "notes and clips")}";
        }
    }

    [RelayCommand]
    private void ToggleAllPages()
    {
        if (IsAllPagesOpen)
        {
            IsAllPagesOpen = false;
            return;
        }

        PageFilter = ReaderPageFilter.All;
        RebuildAllPageTiles();
        IsShortcutListOpen = false;
        IsAllPagesOpen = true;
    }

    [RelayCommand]
    private void CloseAllPages() => IsAllPagesOpen = false;

    [RelayCommand]
    private void SetPageFilter(ReaderPageFilter filter)
    {
        PageFilter = filter;
        RebuildAllPageTiles();
    }

    internal void RebuildAllPageTiles()
    {
        AllPageTiles.Clear();
        var clipPages = _clips.Select(c => c.PageNumber).ToHashSet();
        for (int page = 0; page < PageCount; page++)
        {
            var sample = page < Thumbnails.Count ? Thumbnails[page] : null;
            _pageOverrides.TryGetValue(page, out var pageOverride);
            var type = pageOverride?.PageType ?? PageType.Story;
            bool keep = PageFilter switch
            {
                ReaderPageFilter.Bookmarked => _bookmarkedPages.Contains(page),
                ReaderPageFilter.NotesAndClips => _notedPages.Contains(page) || clipPages.Contains(page),
                ReaderPageFilter.AdsAndDeleted => type is PageType.Advertisement or PageType.Deleted,
                _ => true,
            };
            if (!keep)
            {
                continue;
            }

            AllPageTiles.Add(sample ?? new ReaderThumbnailSample
            {
                CoverBrush = CoverBrush,
                PageNumber = page + 1,
                IsSelected = page == _currentPageIndex,
                IsBookmarked = _bookmarkedPages.Contains(page),
                HasNote = _notedPages.Contains(page),
                PageType = type,
            });
        }

        OnPropertyChanged(nameof(HasNoPageTiles));
        OnPropertyChanged(nameof(AllPagesSummary));
    }

    [RelayCommand]
    private void OpenPageTile(ReaderThumbnailSample? tile)
    {
        if (tile is null)
        {
            return;
        }

        IsAllPagesOpen = false;
        GoToPageFromPalette(tile.PageNumber - 1);
    }

    public IReadOnlyList<int> BookmarkedPageIndexes => _bookmarkedPages.ToList();

    public IReadOnlyList<int> NotedPageIndexes => _notedPages.Concat(_clips.Select(c => c.PageNumber)).Distinct().ToList();

    public void JumpFromScrubber(int pageIndex) => GoToPageFromPalette(pageIndex);

    [ObservableProperty]
    private bool _isShortcutListOpen;

    public ObservableCollection<ReaderShortcutRow> ShortcutRows { get; } = new();

    [RelayCommand]
    private void ToggleShortcutList()
    {
        if (IsShortcutListOpen)
        {
            IsShortcutListOpen = false;
            return;
        }

        ShortcutRows.Clear();
        foreach (var action in Input.Actions.All.Where(a => a.Scope == InputScope.Reader))
        {
            string? keys = Input.ShortcutText(action.Action);
            if (!string.IsNullOrEmpty(keys))
            {
                ShortcutRows.Add(new ReaderShortcutRow(keys, action.Label));
            }
        }

        IsAllPagesOpen = false;
        IsShortcutListOpen = true;
    }

    [ObservableProperty]
    private Bitmap? _loadedCoverImage;

    [ObservableProperty]
    private Bitmap? _nextInOrderCover;

    [ObservableProperty]
    private string? _nextInOrderTitle;

    [ObservableProperty]
    private string? _nextInOrderDetail;

    public bool HasNextInOrder => NextInOrderTitle is not null;

    partial void OnNextInOrderTitleChanged(string? value) => OnPropertyChanged(nameof(HasNextInOrder));

    private void RefreshNextInOrder(PaperbunkrDbContext context, int? nextIssueId)
    {
        NextInOrderCover = null;
        NextInOrderTitle = null;
        NextInOrderDetail = null;
        if (nextIssueId is not int id)
        {
            return;
        }

        var next = context.Issues.Where(i => i.Id == id)
            .Select(i => new { i.Id, i.FilePath, i.FileSize, i.Number, i.PageCount, SeriesName = i.Series!.Name })
            .FirstOrDefault();
        if (next is null)
        {
            return;
        }

        NextInOrderTitle = $"{next.SeriesName} #{next.Number}";
        NextInOrderDetail = next.PageCount is int pages and > 0 ? $"{pages} pages" : null;
        NextInOrderCover = CoverImageCache.Get(next.Id, next.FilePath, next.FileSize);
    }

    [ObservableProperty]
    private string _seriesName = string.Empty;

    [ObservableProperty]
    private string _finishedTitle = string.Empty;

    [ObservableProperty]
    private string _finishedDetail = string.Empty;

    [ObservableProperty]
    private string _endCardNextTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Star1), nameof(Star2), nameof(Star3), nameof(Star4), nameof(Star5))]
    private int _issueRating;

    public bool Star1 => IssueRating >= 1;

    public bool Star2 => IssueRating >= 2;

    public bool Star3 => IssueRating >= 3;

    public bool Star4 => IssueRating >= 4;

    public bool Star5 => IssueRating >= 5;

    public Action<int>? EnqueueMetadataWriteBack { get; set; }

    private void LoadHeader(Issue issue, Series series)
    {
        SeriesName = series.Name;
        IssueRating = issue.Rating is float rating ? (int)rating : 0;
        LoadedCoverImage = CoverImageCache.Get(issue.Id, issue.FilePath, issue.FileSize);
    }

    [RelayCommand]
    private void Rate(string stars)
    {
        if (_loadedIssueId is not int issueId || !int.TryParse(stars, out int value))
        {
            return;
        }

        var rating = new QuickRateScreenViewModel(() => { }, EnqueueMetadataWriteBack);
        rating.Load(issueId);
        rating.Rating = rating.Rating == value ? null : value;
        rating.SaveCommand.Execute(null);
        IssueRating = rating.Rating ?? 0;
    }

    private string? _visitBackground;
    private bool? _visitMargin;
    private ReaderPageFrameStyle? _visitFrame;
    private bool? _visitAutoHide;

    private static readonly (string Value, string Name)[] SwatchColors =
    [
        ("#0B0907", "Ink"),
        ("#171410", "Charcoal"),
        ("#2B2B2E", "Slate"),
        ("#0E0E12", "Night"),
        ("#E9E0CE", "Newsprint"),
        ("#FFFFFF", "White"),
    ];

    private const string AmbientValue = "ambient";

    public ObservableCollection<ReaderSwatch> BackgroundSwatches { get; } = new();

    [ObservableProperty]
    private bool _isPageMarginOn;

    public bool IsToolbarKept => !_autoHideChromeEnabled;

    private AppSettings ApplyVisitOverrides(AppSettings effective)
    {
        if (_visitBackground is null && _visitMargin is null && _visitFrame is null && _visitAutoHide is null)
        {
            return effective;
        }

        var copy = ReaderProfileOverlay.Clone(effective);
        if (_visitBackground == AmbientValue)
        {
            copy.ImageBackgroundMode = ImageBackgroundMode.Ambient;
        }
        else if (_visitBackground is not null)
        {
            copy.ImageBackgroundMode = ImageBackgroundMode.Color;
            copy.BackgroundColor = _visitBackground;
        }

        copy.PageMarginEnabled = _visitMargin ?? copy.PageMarginEnabled;
        copy.ReaderPageFrameStyle = _visitFrame ?? copy.ReaderPageFrameStyle;
        copy.ReaderAutoHideChrome = _visitAutoHide ?? copy.ReaderAutoHideChrome;
        return copy;
    }

    private void ClearVisitOverrides()
    {
        _visitBackground = null;
        _visitMargin = null;
        _visitFrame = null;
        _visitAutoHide = null;
    }

    private void RefreshBackgroundSwatches()
    {
        if (_profile is not { } profile)
        {
            return;
        }

        var effective = ApplyVisitOverrides(profile.Effective);
        BackgroundSwatches.Clear();
        foreach (var (value, name) in SwatchColors)
        {
            bool selected = effective.ImageBackgroundMode == ImageBackgroundMode.Color
                && string.Equals(effective.BackgroundColor, value, StringComparison.OrdinalIgnoreCase);
            BackgroundSwatches.Add(new ReaderSwatch(value, name, new ImmutableSolidColorBrush(Color.Parse(value)), selected));
        }

        var ambient = new ImmutableLinearGradientBrush(
            [new ImmutableGradientStop(0, Color.Parse("#7A2612")), new ImmutableGradientStop(0.5, Color.Parse("#0F0D0B")), new ImmutableGradientStop(1, Color.Parse("#F7931E"))]);
        BackgroundSwatches.Add(new ReaderSwatch(AmbientValue, "Ambient", ambient, effective.ImageBackgroundMode == ImageBackgroundMode.Ambient));
    }

    [RelayCommand]
    private void SetVisitBackground(string value)
    {
        _visitBackground = value;
        RefreshDisplaySettings();
        RefreshAmbientBackdrop();
        RefreshBackgroundSwatches();
    }

    [RelayCommand]
    private void TogglePageMargin()
    {
        _visitMargin = !IsPageMarginOn;
        RefreshDisplaySettings();
    }

    [RelayCommand]
    private void SetPageFrame(ReaderPageFrameStyle frame)
    {
        _visitFrame = frame;
        RefreshDisplaySettings();
    }

    [RelayCommand]
    private void ToggleKeepToolbar()
    {
        _visitAutoHide = IsToolbarKept;
        _autoHideChromeEnabled = _visitAutoHide.Value;
        OnPropertyChanged(nameof(IsToolbarKept));
        ShowChrome = true;
        RestartOverlayAutoHideTimer();
    }

    public bool IsWarmOn => Warmth > 0;

    partial void OnWarmthChanged(double value) => OnPropertyChanged(nameof(IsWarmOn));
}
