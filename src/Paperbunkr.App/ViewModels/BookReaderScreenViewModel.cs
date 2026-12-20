using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Books;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class BookReaderScreenViewModel : ViewModelBase, ITransientScreen
{
    private readonly Action _goBack;

    private int _bookId;
    private IBookTextSource? _source;
    private Book? _book;
    private BookPosition _position;

    private string _currentBlockExcerpt = string.Empty;

    private Size _viewportSize;
    private readonly Stack<BookPosition> _history = new();

    private const double AutoHideDelaySeconds = 3;
    private readonly DispatcherTimer _autoHideTimer;

    private bool _isSeedingSettings;

    private readonly IReadingEventRecorder? _readingEventRecorder;
    private long _sessionStartCharOffset;
    private bool _finishedEmittedThisSession;

    internal Services.Reader.ReaderActivityTracker _activity = new();

    public BookReaderScreenViewModel(Action goBack, IReadingEventRecorder? readingEventRecorder = null)
    {
        _goBack = goBack;
        _readingEventRecorder = readingEventRecorder;

        Settings.PropertyChanged += (_, e) =>
        {
            if (!_isSeedingSettings)
            {
                if (e.PropertyName == nameof(BookReaderSettings.CustomFont) && !string.IsNullOrWhiteSpace(Settings.CustomFont))
                {
                    Settings.FontFamilyOption = BookFontFamilyOption.Custom;
                }

                RecomputeCurrentPage();
            }
        };

        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(AutoHideDelaySeconds) };
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            if (!IsAnyDrawerOpen)
            {
                IsChromeVisible = false;
                IsToolsExpanded = false;
            }
        };
    }

    public bool IsAnyDrawerOpen => IsTocOpen || IsFontSheetOpen || IsBookmarksOpen || IsHighlightsOpen || IsSearchOpen;

    public void NotifyPointerActivity(bool nearTopEdge)
    {
        if (IsAnyDrawerOpen)
        {
            return;
        }

        if (!IsChromeVisible)
        {
            if (nearTopEdge)
            {
                IsChromeVisible = true;
                if (AutoHideChromeToggle)
                {
                    RestartAutoHideTimer();
                }
            }

            return;
        }

        if (AutoHideChromeToggle)
        {
            RestartAutoHideTimer();
        }
    }

    public void NotifyKeyActivity()
    {
        if (IsAnyDrawerOpen || IsChromeVisible)
        {
            return;
        }

        IsChromeVisible = true;
        if (AutoHideChromeToggle)
        {
            RestartAutoHideTimer();
        }
    }

    private void RestartAutoHideTimer()
    {
        _autoHideTimer.Stop();
        if (!_pointerOverChrome)
        {
            _autoHideTimer.Start();
        }
    }

    private bool _pointerOverChrome;

    public void SetPointerOverChrome(bool over)
    {
        _pointerOverChrome = over;
        if (over)
        {
            _autoHideTimer.Stop();
        }
        else if (AutoHideChromeToggle && IsChromeVisible && !IsAnyDrawerOpen)
        {
            RestartAutoHideTimer();
        }
    }

    public BookReaderSettings Settings { get; } = new();

    public ObservableCollection<BookChapterSummary> TableOfContents { get; } = new();

    public ObservableCollection<BookTocGroup> TocGroups { get; } = new();

    private void RebuildTocGroups()
    {
        var previousExpandedByFirstChapterIndex = TocGroups
            .Where(g => g.PartTitle is not null && g.Chapters.Count > 0)
            .ToDictionary(g => g.Chapters[0].Index, g => g.IsExpanded);
        TocGroups.Clear();

        BookTocGroup? current = null;
        foreach (var chapter in TableOfContents)
        {
            bool startsNewGroup = chapter.PartTitle is null || current is null || current.PartTitle != chapter.PartTitle;
            if (startsNewGroup)
            {
                current = new BookTocGroup
                {
                    PartTitle = chapter.PartTitle,
                    IsExpanded = chapter.PartTitle is null
                        || !previousExpandedByFirstChapterIndex.TryGetValue(chapter.Index, out bool wasExpanded)
                        || wasExpanded,
                };
                TocGroups.Add(current);
            }

            current!.Chapters.Add(chapter);
        }
    }

    private IReadOnlyList<BookTocEntry> _tocEntries = Array.Empty<BookTocEntry>();

    private int _activeTocEntry = -1;

    private void RefreshTocActive(bool force)
    {
        int active = _units.Units.Count > 0 ? _units.RowOf(_unitIndex) : BookTocBuilder.ActiveIndex(_tocEntries, _position.ChapterIndex, CurrentChapterHtml, _position.BlockId);
        if (!force && active == _activeTocEntry)
        {
            return;
        }

        _activeTocEntry = active;
        for (int i = 0; i < TableOfContents.Count; i++)
        {
            var row = TableOfContents[i];
            TableOfContents[i] = new BookChapterSummary
            {
                Index = row.Index,
                Title = row.Title,
                Fragment = row.Fragment,
                Number = row.Number,
                Preview = row.Preview,
                State = i < active ? BookChapterState.Read : i == active ? BookChapterState.Current : BookChapterState.Unread,
                IsActive = i == active,
                PartTitle = row.PartTitle,
            };
        }

        RebuildTocGroups();
    }

    private static string ChapterPreview(IBookTextSource source, int chapterIndex)
    {
        if (chapterIndex < 0 || chapterIndex >= source.Chapters.Count)
        {
            return string.Empty;
        }

        string text = source.Chapters[chapterIndex].Paragraphs.Select(p => p.Text.Trim()).FirstOrDefault(t => t.Length > 40) ?? string.Empty;
        return text.Length > 160 ? text[..160].TrimEnd() + "…" : text;
    }

    public ObservableCollection<BookBookmarkSummary> Bookmarks { get; } = new();

    public ObservableCollection<BookHighlightSummary> Highlights { get; } = new();

    public IReadOnlyList<BookHighlightSummary> GetCurrentChapterHighlights() =>
        Highlights.Where(h => h.ChapterIndex == _position.ChapterIndex).ToList();

    public ObservableCollection<BookSearchResult> SearchResults { get; } = new();

    [ObservableProperty]
    private string _bookTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    private string _chapterTitle = string.Empty;

    [ObservableProperty]
    private string? _currentChapterHtml;

    public string? BookLanguage { get; private set; }

    [ObservableProperty]
    private bool _isChromeVisible;

    [ObservableProperty]
    private bool _autoHideChromeToggle = true;

    [ObservableProperty]
    private bool _isToolsExpanded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyDrawerOpen))]
    private bool _isTocOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyDrawerOpen))]
    private bool _isFontSheetOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyDrawerOpen))]
    private bool _isBookmarksOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyDrawerOpen))]
    private bool _isHighlightsOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyDrawerOpen))]
    private bool _isSearchOpen;

    [ObservableProperty]
    private bool _isHighlightPopupOpen;

    [ObservableProperty]
    private bool _isEditingExistingHighlight;

    [ObservableProperty]
    private string _highlightPopupNote = string.Empty;

    [ObservableProperty]
    private Rect _highlightPopupAnchorRect;

    private (string BlockId, int StartOffset, int Length, string Excerpt)? _pendingHighlightSelection;
    private int? _editingHighlightId;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _isCurrentPositionBookmarked;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressFraction))]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    private double _progressPercent;

    [ObservableProperty]
    private bool _canGoPrevious;

    [ObservableProperty]
    private string _readingPositionAnnouncement = string.Empty;

    partial void OnSearchQueryChanged(string value) => RunSearch(value);

    partial void OnAutoHideChromeToggleChanged(bool value)
    {
        if (!value)
        {
            _autoHideTimer.Stop();
        }

        using var context = PaperbunkrDb.CreateContext();
        var appSettings = context.GetOrCreateAppSettings();
        appSettings.BookReaderAutoHideChrome = value;
        context.SaveChanges();
    }

    public void LoadBook(int bookId, BookPosition? startAt = null)
    {
        IsFinishStageOpen = false;
        if (IsFontSheetOpen && _bookId != 0)
        {
            PersistSettingsOverride();
        }

        EndReadingSession();
        _source?.Dispose();
        _source = null;
        _history.Clear();
        SearchResults.Clear();
        SearchQuery = string.Empty;

        _bookId = bookId;
        _sessionEnded = false;

        using var context = PaperbunkrDb.CreateContext();
        _book = context.Books.Include(b => b.Bookmarks).Include(b => b.Highlights).Single(b => b.Id == bookId);

        _isSeedingSettings = true;
        var appSettings = context.GetOrCreateAppSettings();
        Settings.FontSize = _book.FontSizeOverride ?? appSettings.BookReaderFontSize;
        Settings.FontFamilyOption = _book.FontFamilyOverride ?? appSettings.BookReaderFontFamily;
        Settings.LineSpacing = _book.LineSpacingOverride ?? appSettings.BookReaderLineSpacing;
        Settings.CharacterSpacing = _book.CharacterSpacingOverride ?? appSettings.BookReaderCharacterSpacing;
        Settings.WordSpacing = _book.WordSpacingOverride ?? appSettings.BookReaderWordSpacing;
        Settings.ParagraphSpacing = _book.ParagraphSpacingOverride ?? appSettings.BookReaderParagraphSpacing;
        Settings.PageMargin = _book.PageMarginOverride ?? appSettings.BookReaderPageMargin;
        Settings.Theme = _book.ThemeOverride ?? appSettings.BookReaderTheme;
        Settings.Justify = _book.JustifyOverride ?? appSettings.BookReaderJustify;
        Settings.Hyphenate = _book.HyphenateOverride ?? appSettings.BookReaderHyphenate;
        Settings.UsePublisherStyles = appSettings.BookReaderUsePublisherStyles;
        Settings.CustomFont = appSettings.BookReaderCustomFont;
        BookLanguage = _book.LanguageISO;
        SeedAids(appSettings);
        SeedLookUp(appSettings);
        SeedSpeech(appSettings);
        SeedLayout(appSettings);
        _isSeedingSettings = false;
        AutoHideChromeToggle = appSettings.BookReaderAutoHideChrome;
        _autoHideTimer.Stop();

        _source = BookTextSourceFactory.Create(_book.Format, _book.FilePath);

        BookTitle = _book.Title;

        TableOfContents.Clear();
        _tocEntries = BookTocBuilder.Build(_source.Chapters);
        for (int i = 0; i < _tocEntries.Count; i++)
        {
            TableOfContents.Add(new BookChapterSummary
            {
                Index = _tocEntries[i].ChapterIndex,
                Title = _tocEntries[i].Title,
                Fragment = _tocEntries[i].Fragment,
                Number = i + 1,
                Preview = ChapterPreview(_source, _tocEntries[i].ChapterIndex),
                State = i == 0 ? BookChapterState.Current : BookChapterState.Unread,
                IsActive = i == 0,
                PartTitle = _tocEntries[i].PartTitle,
            });
        }

        RebuildTocGroups();
        BuildUnits(_source);

        Bookmarks.Clear();
        foreach (var bookmark in _book.Bookmarks.OrderByDescending(b => b.CreatedTime))
        {
            Bookmarks.Add(ToSummary(bookmark));
        }

        Highlights.Clear();
        foreach (var highlight in _book.Highlights.OrderByDescending(h => h.CreatedTime))
        {
            Highlights.Add(ToSummary(highlight));
        }

        if (startAt is { } start)
        {
            int clamped = Math.Clamp(start.ChapterIndex, 0, Math.Max(0, _source.Chapters.Count - 1));
            _position = new BookPosition(clamped, start.BlockId, start.ProgressionFraction);
        }
        else
        {
            int chapterIndex = Math.Clamp(_book.LastChapterIndex, 0, Math.Max(0, _source.Chapters.Count - 1));
            _position = new BookPosition(chapterIndex, _book.LastBlockId, _book.LastProgressionFraction ?? 0);
        }

        _book.LastOpenedTime = DateTime.UtcNow;
        _book.ChapterCount = _source.Chapters.Count;
        _book.CharacterCount = (int)Math.Min(int.MaxValue, TotalSourceChars());
        _book.Status = BookReadingStatus.Reading;
        context.SaveChanges();

        _sessionStartCharOffset = CharOffsetOf(_position);
        _finishedEmittedThisSession = false;
        _readingEventRecorder?.RecordOpened(ReadingItemType.Novel, _book.Id, _book.BookSeriesId, publisher: null, primaryGenre: FirstGenre(context, _book.Id));
        _activity.Start();

        IsTocOpen = false;
        IsFontSheetOpen = false;
        IsBookmarksOpen = false;
        IsHighlightsOpen = false;
        IsSearchOpen = false;
        IsHighlightPopupOpen = false;
        IsChromeVisible = true;
        if (AutoHideChromeToggle)
        {
            RestartAutoHideTimer();
        }

        RecomputeCurrentPage();
        PositionRestoreRequested?.Invoke(_position.BlockId);
        StartPageMap(appSettings.BookPageWordsMin, appSettings.BookPageWordsMax);
    }

    public void UpdateViewportSize(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0 || size == _viewportSize)
        {
            return;
        }

        _viewportSize = size;
        RecomputeCurrentPage();
    }

    [RelayCommand]
    private void ToggleChrome()
    {
        if (IsAnyDrawerOpen)
        {
            CloseAllOverlays();
            return;
        }

        IsChromeVisible = !IsChromeVisible;
        if (!IsChromeVisible)
        {
            IsToolsExpanded = false;
        }
        if (IsChromeVisible && AutoHideChromeToggle)
        {
            RestartAutoHideTimer();
        }
        else
        {
            _autoHideTimer.Stop();
        }
    }

    private void CloseAllOverlays()
    {
        if (IsFontSheetOpen)
        {
            PersistSettingsOverride();
        }

        IsTocOpen = false;
        IsFontSheetOpen = false;
        IsBookmarksOpen = false;
        IsHighlightsOpen = false;
        IsSearchOpen = false;
        IsHighlightPopupOpen = false;
    }

    [RelayCommand]
    private void CloseReaderPanel() => Dispatcher.UIThread.Post(CloseAllOverlays);

    [RelayCommand]
    private void OpenToc()
    {
        CloseAllOverlays();
        IsTocOpen = true;
    }

    [RelayCommand]
    private void CloseToc() => IsTocOpen = false;

    [RelayCommand]
    private void AnnounceReadingPosition()
    {
        if (_source is null)
        {
            return;
        }

        string title = _unitIndex < _units.Units.Count ? _units.Units[_unitIndex].Title : _source.Chapters[_position.ChapterIndex].Title;
        ReadingPositionAnnouncement = $"Chapter {_unitIndex + 1} of {Math.Max(1, _units.Units.Count)}: {title}";
    }

    [RelayCommand]
    private void OpenFontSheet()
    {
        CloseAllOverlays();
        RefreshSpeechAvailability();
        IsFontSheetOpen = true;
    }

    [RelayCommand]
    private void ToggleTools() => IsToolsExpanded = !IsToolsExpanded;

    [RelayCommand]
    private void CloseFontSheet()
    {
        PersistSettingsOverride();
        IsFontSheetOpen = false;
    }

    [RelayCommand]
    private async Task ExportAnnotations()
    {
        var filePicker = new FilePickerService();
        string? path = await filePicker.PickSaveFileWithFormatAsync(
            "Export Annotations", $"{BookTitle}.md",
            ("md", "Markdown"), ("csv", "CSV"), ("json", "JSON"));
        if (path is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".csv":
                AnnotationExportService.ExportCsv(context, _bookId, path);
                break;
            case ".json":
                AnnotationExportService.ExportJson(context, _bookId, path);
                break;
            default:
                AnnotationExportService.ExportMarkdown(context, _bookId, path);
                break;
        }
    }

    private void PersistSettingsOverride()
    {
        if (_bookId == 0)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.FirstOrDefault(b => b.Id == _bookId);
        if (book is null)
        {
            return;
        }

        book.FontSizeOverride = Settings.FontSize;
        book.FontFamilyOverride = Settings.FontFamilyOption;
        book.LineSpacingOverride = Settings.LineSpacing;
        book.CharacterSpacingOverride = Settings.CharacterSpacing;
        book.WordSpacingOverride = Settings.WordSpacing;
        book.ParagraphSpacingOverride = Settings.ParagraphSpacing;
        book.PageMarginOverride = Settings.PageMargin;
        book.ThemeOverride = Settings.Theme;
        book.JustifyOverride = Settings.Justify;
        book.HyphenateOverride = Settings.Hyphenate;

        var appSettings = context.GetOrCreateAppSettings();
        appSettings.BookReaderUsePublisherStyles = Settings.UsePublisherStyles;
        appSettings.BookReaderCustomFont = Settings.CustomFont;
        context.SaveChanges();
    }

    [RelayCommand]
    private void OpenBookmarks()
    {
        CloseAllOverlays();
        IsBookmarksOpen = true;
    }

    [RelayCommand]
    private void CloseBookmarks() => IsBookmarksOpen = false;

    [RelayCommand]
    private void OpenHighlights()
    {
        CloseAllOverlays();
        IsHighlightsOpen = true;
    }

    [RelayCommand]
    private void CloseHighlights() => IsHighlightsOpen = false;

    [RelayCommand]
    private void GoToHighlight(BookHighlightSummary? highlight)
    {
        if (highlight is null || _source is null)
        {
            return;
        }

        _history.Push(_position);
        _position = new BookPosition(highlight.ChapterIndex, highlight.BlockId);
        NoteJump(_history.Peek(), _position);
        Dispatcher.UIThread.Post(() => IsHighlightsOpen = false);
        RecomputeCurrentPage();
        PersistPosition();
        PositionRestoreRequested?.Invoke(highlight.BlockId);
    }

    [RelayCommand]
    private void DeleteHighlight(BookHighlightSummary? highlight)
    {
        if (highlight is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var entity = context.BookHighlights.FirstOrDefault(h => h.Id == highlight.Id);
        if (entity is not null)
        {
            context.BookHighlights.Remove(entity);
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(() => Highlights.Remove(highlight));
        RecomputeCurrentPage();
    }

    public void OnWebViewSelectionCompleted(string blockId, int startOffset, int length, string excerpt, Rect anchorRectInRootGrid)
    {
        _pendingHighlightSelection = (blockId, startOffset, length, Truncate(excerpt, 140));
        _editingHighlightId = null;
        UpdateLookUpState(excerpt);

        IsEditingExistingHighlight = false;
        HighlightPopupNote = string.Empty;
        HighlightPopupAnchorRect = anchorRectInRootGrid;
        IsHighlightPopupOpen = true;
    }

    public void OnWebViewHighlightTapped(int highlightId, Rect anchorRectInRootGrid)
    {
        var summary = Highlights.FirstOrDefault(h => h.Id == highlightId);
        if (summary is null)
        {
            return;
        }

        _pendingHighlightSelection = null;
        _editingHighlightId = summary.Id;
        UpdateLookUpState(string.Empty);

        IsEditingExistingHighlight = true;
        HighlightPopupNote = summary.Note ?? string.Empty;
        HighlightPopupAnchorRect = anchorRectInRootGrid;
        IsHighlightPopupOpen = true;
    }

    public void OnPositionCaptured(string blockId, double progressionFraction, string excerpt)
    {
        if (!IsAutoScrolling)
        {
            _activity.NoteInput();
        }

        if (_source is null)
        {
            return;
        }

        ClearJumpBackAfterSettle();
        _position = new BookPosition(_position.ChapterIndex, blockId, progressionFraction);
        _currentBlockExcerpt = excerpt;
        IsCurrentPositionBookmarked = Bookmarks.Any(b => b.ChapterIndex == _position.ChapterIndex && b.BlockId == blockId);
        RefreshTocActive(force: false);
        RefreshFooter();
        PersistPosition();
    }

    [RelayCommand]
    private void PickHighlightColor(BookHighlightColor color)
    {
        using var context = PaperbunkrDb.CreateContext();

        if (_editingHighlightId is { } id)
        {
            var entity = context.BookHighlights.FirstOrDefault(h => h.Id == id);
            if (entity is not null)
            {
                entity.Color = color;
                entity.Note = string.IsNullOrWhiteSpace(HighlightPopupNote) ? null : HighlightPopupNote;
                context.SaveChanges();

                int index = Highlights.ToList().FindIndex(h => h.Id == id);
                if (index >= 0)
                {
                    Highlights[index] = ToSummary(entity);
                }
            }
        }
        else if (_pendingHighlightSelection is { } selection)
        {
            var entity = new BookHighlight
            {
                BookId = _bookId,
                ChapterIndex = _position.ChapterIndex,
                BlockId = selection.BlockId,
                StartOffset = selection.StartOffset,
                Length = selection.Length,
                Color = color,
                Note = string.IsNullOrWhiteSpace(HighlightPopupNote) ? null : HighlightPopupNote,
                Excerpt = selection.Excerpt,
                CreatedTime = DateTime.UtcNow,
            };
            context.BookHighlights.Add(entity);
            context.SaveChanges();

            Highlights.Insert(0, ToSummary(entity));
        }

        Dispatcher.UIThread.Post(() => IsHighlightPopupOpen = false);
        _pendingHighlightSelection = null;
        _editingHighlightId = null;
    }

    [RelayCommand]
    private void DeleteHighlightFromPopup()
    {
        if (_editingHighlightId is { } id)
        {
            var summary = Highlights.FirstOrDefault(h => h.Id == id);
            if (summary is not null)
            {
                DeleteHighlight(summary);
            }
        }

        Dispatcher.UIThread.Post(() => IsHighlightPopupOpen = false);
        _editingHighlightId = null;
    }

    [RelayCommand]
    private void CancelHighlightPopup()
    {
        Dispatcher.UIThread.Post(() => IsHighlightPopupOpen = false);
        _pendingHighlightSelection = null;
        _editingHighlightId = null;
        _selectedText = string.Empty;
    }

    [RelayCommand]
    private void OpenSearch()
    {
        CloseAllOverlays();
        IsSearchOpen = true;
    }

    [RelayCommand]
    private void CloseSearch()
    {
        IsSearchOpen = false;
        SearchQuery = string.Empty;
    }

    [RelayCommand]
    private void GoToChapter(BookChapterSummary? chapter)
    {
        if (chapter is null || _source is null)
        {
            return;
        }

        _history.Push(_position);
        _position = new BookPosition(chapter.Index, chapter.Fragment);
        NoteJump(_history.Peek(), _position);
        Dispatcher.UIThread.Post(() => IsTocOpen = false);
        RecomputeCurrentPage();
        PersistPosition();
        if (chapter.Fragment is not null)
        {
            PositionRestoreRequested?.Invoke(chapter.Fragment);
        }
    }

    [RelayCommand]
    private void PreviousChapter()
    {
        int current = TableOfContents.ToList().FindIndex(chapter => chapter.IsActive);
        if (current > 0)
        {
            GoToChapter(TableOfContents[current - 1]);
        }
    }

    [RelayCommand]
    private void NextChapter()
    {
        int current = TableOfContents.ToList().FindIndex(chapter => chapter.IsActive);
        if (current >= 0 && current + 1 < TableOfContents.Count)
        {
            GoToChapter(TableOfContents[current + 1]);
        }
    }

    [RelayCommand]
    private void NextPage()
    {
        if (_source is null || IsFinishStageOpen)
        {
            return;
        }

        ClearJumpBack();
        StopSpeaking();
        _history.Push(_position);

        if (_unitIndex + 1 < _units.Units.Count)
        {
            _position = StartOf(_unitIndex + 1);
        }
        else
        {
            _history.Pop();
            PersistPosition(markFinished: true);
            ShowFinishStage();
            return;
        }

        RecomputeCurrentPage();
        PersistPosition();
    }

    [RelayCommand]
    private void PreviousPage()
    {
        if (_source is null || _unitIndex <= 0)
        {
            return;
        }

        ClearJumpBack();
        StopSpeaking();
        _position = StartOf(_unitIndex - 1);
        RecomputeCurrentPage();
        PersistPosition();
        PositionRestoreRequested?.Invoke(LastPageAnchor);
    }

    [RelayCommand]
    private void Close()
    {
        EndReadingSession();
        _goBack();
    }

    [RelayCommand]
    private void SetFontFamily(BookFontFamilyOption option) => Settings.FontFamilyOption = option;

    [RelayCommand]
    private void SetLineSpacing(BookLineSpacingOption option) => Settings.LineSpacing = option;

    [RelayCommand]
    private void SetTheme(BookTheme theme) => Settings.Theme = theme;

    [RelayCommand]
    private void ToggleBookmark()
    {
        if (_source is null)
        {
            return;
        }

        string blockId = _position.BlockId ?? string.Empty;

        var existing = Bookmarks.FirstOrDefault(b => b.ChapterIndex == _position.ChapterIndex && b.BlockId == blockId);
        if (existing is not null)
        {
            DeleteBookmark(existing);
            return;
        }

        var chapter = _source.Chapters[_position.ChapterIndex];
        string excerpt = string.IsNullOrEmpty(_currentBlockExcerpt) ? chapter.Title : _currentBlockExcerpt;

        using var context = PaperbunkrDb.CreateContext();
        var bookmark = new BookBookmark
        {
            BookId = _bookId,
            ChapterIndex = _position.ChapterIndex,
            BlockId = blockId,
            ProgressionFraction = _position.ProgressionFraction,
            Excerpt = excerpt,
            CreatedTime = DateTime.UtcNow,
        };
        context.BookBookmarks.Add(bookmark);
        context.SaveChanges();

        Bookmarks.Insert(0, ToSummary(bookmark, chapter.Title));
        IsCurrentPositionBookmarked = true;
    }

    [RelayCommand]
    private void DeleteBookmark(BookBookmarkSummary? bookmark)
    {
        if (bookmark is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var entity = context.BookBookmarks.FirstOrDefault(b => b.Id == bookmark.Id);
        if (entity is not null)
        {
            context.BookBookmarks.Remove(entity);
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(() => Bookmarks.Remove(bookmark));
        if (bookmark.ChapterIndex == _position.ChapterIndex && bookmark.BlockId == (_position.BlockId ?? string.Empty))
        {
            IsCurrentPositionBookmarked = false;
        }
    }

    public event Action<string?>? PositionRestoreRequested;

    [RelayCommand]
    private void GoToBookmark(BookBookmarkSummary? bookmark)
    {
        if (bookmark is null || _source is null)
        {
            return;
        }

        _history.Push(_position);
        _position = new BookPosition(bookmark.ChapterIndex, bookmark.BlockId);
        NoteJump(_history.Peek(), _position);
        Dispatcher.UIThread.Post(() => IsBookmarksOpen = false);
        RecomputeCurrentPage();
        PersistPosition();
        PositionRestoreRequested?.Invoke(bookmark.BlockId);
    }

    [RelayCommand]
    private void GoToSearchResult(BookSearchResult? result)
    {
        if (result is null || _source is null)
        {
            return;
        }

        _history.Push(_position);
        _position = new BookPosition(result.ChapterIndex, result.BlockId);
        NoteJump(_history.Peek(), _position);
        Dispatcher.UIThread.Post(() => IsSearchOpen = false);
        SearchQuery = string.Empty;
        RecomputeCurrentPage();
        PersistPosition();
        if (result.BlockId is not null)
        {
            PositionRestoreRequested?.Invoke(result.BlockId);
        }
    }

    private void RunSearch(string query)
    {
        SearchResults.Clear();

        if (_source is not null && query.Trim().Length >= 2)
        {
            const int maxResults = 200;
            for (int chapterIndex = 0; chapterIndex < _source.Chapters.Count && SearchResults.Count < maxResults; chapterIndex++)
            {
                var chapter = _source.Chapters[chapterIndex];
                int[] offsets = BookPaginator.ComputeParagraphOffsets(chapter.Paragraphs);
                IReadOnlyList<(string Id, string Text)>? blocks = null;
                int lastBlock = -1;

                for (int p = 0; p < chapter.Paragraphs.Count && SearchResults.Count < maxResults; p++)
                {
                    string text = chapter.Paragraphs[p].Text;
                    int matchIndex = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
                    if (matchIndex < 0)
                    {
                        continue;
                    }

                    blocks ??= chapterIndex < _injectedFiles.Length && _injectedFiles[chapterIndex] is { } injected
                        ? BlockIdInjector.Blocks(injected)
                        : Array.Empty<(string Id, string Text)>();
                    int block = FindSearchBlock(blocks, text, matchIndex, query.Length, lastBlock);
                    if (block >= 0)
                    {
                        lastBlock = block;
                    }

                    SearchResults.Add(new BookSearchResult
                    {
                        ChapterIndex = chapterIndex,
                        CharacterOffset = offsets[p],
                        BlockId = block >= 0 ? blocks[block].Id : null,
                        ChapterTitle = chapter.Title,
                        Excerpt = BuildSearchExcerpt(text, matchIndex, query.Length),
                    });
                }
            }
        }

        OnPropertyChanged(nameof(HasNoSearchResults));
    }

    public bool HasNoSearchResults => SearchQuery.Trim().Length >= 2 && SearchResults.Count == 0;

    internal static int FindSearchBlock(IReadOnlyList<(string Id, string Text)> blocks, string paragraph, int matchIndex, int matchLength, int afterBlock)
    {
        int from = Math.Max(0, matchIndex - 24);
        int to = Math.Min(paragraph.Length, matchIndex + matchLength + 24);
        string window = BlockIdInjector.CollapseWhitespace(paragraph.Substring(from, to - from));
        int fallback = -1;
        for (int i = 0; i < blocks.Count; i++)
        {
            if (!blocks[i].Text.Contains(window, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (i > afterBlock)
            {
                return i;
            }

            if (fallback < 0)
            {
                fallback = i;
            }
        }

        return fallback;
    }

    private static string BuildSearchExcerpt(string text, int matchIndex, int matchLength)
    {
        const int context = 40;
        int start = Math.Max(0, matchIndex - context);
        int end = Math.Min(text.Length, matchIndex + matchLength + context);

        string excerpt = text[start..end];
        if (start > 0) excerpt = "…" + excerpt;
        if (end < text.Length) excerpt += "…";
        return excerpt;
    }

    private static string Truncate(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";

    private BookBookmarkSummary ToSummary(BookBookmark bookmark)
    {
        string chapterTitle = _source is not null && bookmark.ChapterIndex < _source.Chapters.Count
            ? _source.Chapters[bookmark.ChapterIndex].Title
            : string.Empty;
        return ToSummary(bookmark, chapterTitle);
    }

    private static BookBookmarkSummary ToSummary(BookBookmark bookmark, string chapterTitle) => new()
    {
        Id = bookmark.Id,
        ChapterIndex = bookmark.ChapterIndex,
        BlockId = bookmark.BlockId,
        ChapterTitle = chapterTitle,
        Excerpt = bookmark.Excerpt,
        CreatedTime = bookmark.CreatedTime,
    };

    private BookHighlightSummary ToSummary(BookHighlight highlight)
    {
        string chapterTitle = _source is not null && highlight.ChapterIndex < _source.Chapters.Count
            ? _source.Chapters[highlight.ChapterIndex].Title
            : string.Empty;
        return new BookHighlightSummary
        {
            Id = highlight.Id,
            ChapterIndex = highlight.ChapterIndex,
            BlockId = highlight.BlockId,
            StartOffset = highlight.StartOffset,
            Length = highlight.Length,
            Color = highlight.Color,
            Note = highlight.Note,
            ChapterTitle = chapterTitle,
            Excerpt = highlight.Excerpt,
            CreatedTime = highlight.CreatedTime,
        };
    }

    private void PersistPosition(bool markFinished = false)
    {
        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.FirstOrDefault(b => b.Id == _bookId);
        if (book is null)
        {
            return;
        }

        book.LastChapterIndex = _position.ChapterIndex;
        book.LastBlockId = string.IsNullOrEmpty(_position.BlockId) ? null : _position.BlockId;
        book.LastProgressionFraction = _position.ProgressionFraction;
        book.LastOpenedTime = DateTime.UtcNow;

        if (Paperbunkr.App.Services.Books.QuoteExcerpt.Cut(_currentBlockExcerpt) is { } quote)
        {
            book.LastExcerpt = quote;
        }
        if (markFinished)
        {
            book.Finished = true;
        }

        context.SaveChanges();

        if (markFinished && !_finishedEmittedThisSession)
        {
            _finishedEmittedThisSession = true;
            int pages = ReadingPageMath.EstimatePagesFromChars(CharOffsetOf(_position) - _sessionStartCharOffset);
            _readingEventRecorder?.RecordFinished(
                ReadingItemType.Novel, book.Id, book.BookSeriesId, publisher: null, primaryGenre: FirstGenre(context, book.Id),
                pagesRead: pages > 0 ? pages : null);
        }
    }

    private static string? FirstGenre(Paperbunkr.Data.PaperbunkrDbContext context, int bookId) =>
        context.BookTags
            .Where(t => t.BookId == bookId && t.Field == BookTagField.Genre)
            .OrderBy(t => t.Id)
            .Select(t => t.Value)
            .FirstOrDefault();

    private long TotalSourceChars()
    {
        if (_source is null)
        {
            return 0;
        }

        long total = 0;
        foreach (var chapter in _source.Chapters)
        {
            total += ChapterChars(chapter);
        }

        return total;
    }

    private static long ChapterChars(cYo.Projects.ComicRack.Engine.IO.Provider.Books.BookChapter chapter)
    {
        long total = 0;
        foreach (var paragraph in chapter.Paragraphs)
        {
            total += paragraph.Text?.Length ?? 0;
        }

        return total;
    }

    private long CharOffsetOf(BookPosition position)
    {
        if (_source is null)
        {
            return 0;
        }

        long total = 0;
        int chapterIndex = Math.Clamp(position.ChapterIndex, 0, Math.Max(0, _source.Chapters.Count - 1));
        for (int i = 0; i < chapterIndex && i < _source.Chapters.Count; i++)
        {
            total += ChapterChars(_source.Chapters[i]);
        }

        if (chapterIndex < _source.Chapters.Count)
        {
            long chapterChars = ChapterChars(_source.Chapters[chapterIndex]);
            total += (long)(Math.Clamp(position.ProgressionFraction, 0, 1) * chapterChars);
        }

        return total;
    }

    private void EndReadingSession()
    {
        if (_bookId == 0 || _source is null || _sessionEnded)
        {
            return;
        }

        _sessionEnded = true;

        int pages = ReadingPageMath.EstimatePagesFromChars(CharOffsetOf(_position) - _sessionStartCharOffset);
        int activeSeconds = _activity.Stop();
        _readingEventRecorder?.UpdateSessionPages(ReadingItemType.Novel, _bookId, pages, activeSeconds);
        ClearJumpBack();
        IsAutoScrolling = false;
        StopSpeaking();
        ShowSessionSummary(activeSeconds, pages);
    }

    private void RecomputeCurrentPage()
    {
        if (_source is null || _viewportSize.Width <= 0 || _viewportSize.Height <= 0)
        {
            return;
        }

        bool CurrentChapterHasNothingToShow(int index)
        {
            var chapter = _source.Chapters[index];
            return chapter.Paragraphs.Count == 0
                && (chapter.Html is null || !chapter.Html.Contains("data:image", StringComparison.OrdinalIgnoreCase));
        }

        if (CurrentChapterHasNothingToShow(_position.ChapterIndex))
        {
            int count = _source.Chapters.Count;
            int withContent = Enumerable.Range(_position.ChapterIndex, count - _position.ChapterIndex).Concat(Enumerable.Range(0, _position.ChapterIndex).Reverse())
                .FirstOrDefault(i => !CurrentChapterHasNothingToShow(i), -1);
            if (withContent >= 0 && withContent != _position.ChapterIndex)
            {
                _position = new BookPosition(withContent);
            }
        }

        _unitIndex = UnitOfPosition(_position);
        string title = _unitIndex < _units.Units.Count ? _units.Units[_unitIndex].Title : _source.Chapters[_position.ChapterIndex].Title;

        ChapterTitle = title;
        ReadingPositionAnnouncement = title;
        CanGoPrevious = _unitIndex > 0;
        CurrentChapterHtml = CurrentUnitHtml();

        RefreshTocActive(force: true);

        ProgressPercent = 0;
        RefreshFooter();

        IsCurrentPositionBookmarked = Bookmarks.Any(b => b.ChapterIndex == _position.ChapterIndex && b.BlockId == (_position.BlockId ?? string.Empty));
    }
}
