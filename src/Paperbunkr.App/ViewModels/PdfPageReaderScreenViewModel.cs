using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class PdfPageReaderScreenViewModel : ViewModelBase, ITransientScreen
{
    private readonly Action _goBack;
    private IPageImageDecoder? _decoder;

    private int _bookId;

    private readonly IReadingEventRecorder? _readingEventRecorder;
    private int _sessionMaxPage;

    private readonly Services.Reader.ReaderActivityTracker _activity = new();
    private bool _finishedEmittedThisSession;
    private int? _sessionSeriesId;

    public PdfPageReaderScreenViewModel(Action goBack, IReadingEventRecorder? readingEventRecorder = null)
    {
        _goBack = goBack;
        _readingEventRecorder = readingEventRecorder;
    }

    public ObservableCollection<BookAnnotationImageSummary> AnnotationImages { get; } = new();

    [ObservableProperty]
    private bool _isCaptureMode;

    [ObservableProperty]
    private bool _isCapturesOpen;

    [ObservableProperty]
    private string _bookTitle = string.Empty;

    [ObservableProperty]
    private Bitmap? _currentPage;

    [ObservableProperty]
    private int _pageIndex;

    [ObservableProperty]
    private int _pageCount = 1;

    [ObservableProperty]
    private bool _highQualityPageDisplay = true;

    [ObservableProperty]
    private string? _errorMessage;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    public double ProgressFraction => PageCount > 1 ? (double)PageIndex / (PageCount - 1) : 0;

    public int PageNumber => PageIndex + 1;

    public string ProgressLabel => $"{PageNumber} / {PageCount}";

    public double PageSeek
    {
        get => PageIndex;
        set
        {
            int target = Math.Clamp((int)Math.Round(value), 0, Math.Max(0, PageCount - 1));
            int delta = target - PageIndex;
            if (delta != 0)
            {
                ChangePage(delta);
            }
        }
    }

    public double PageSeekMaximum => Math.Max(0, PageCount - 1);

    public string ZoomLabel => $"{ZoomLevel:P0}";

    partial void OnPageIndexChanged(int value)
    {
        _activity.NoteInput();
        OnPropertyChanged(nameof(PageNumber));
        OnPropertyChanged(nameof(ProgressLabel));
        OnPropertyChanged(nameof(PageSeek));
    }

    partial void OnPageCountChanged(int value)
    {
        OnPropertyChanged(nameof(ProgressLabel));
        OnPropertyChanged(nameof(PageSeekMaximum));
        OnPropertyChanged(nameof(ProgressFraction));
    }

    private double _zoomLevel = 1.0;

    public double ZoomLevel
    {
        get => _zoomLevel;
        set
        {
            double clamped = Math.Clamp(value, 1.0, 4.0);
            if (SetProperty(ref _zoomLevel, clamped))
            {
                OnPropertyChanged(nameof(ZoomLabel));
                if (clamped == 1.0)
                {
                    PanOffsetX = 0;
                    PanOffsetY = 0;
                }
            }
        }
    }

    [ObservableProperty]
    private double _panOffsetX;

    [ObservableProperty]
    private double _panOffsetY;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanvasBackground))]
    private BookTheme _theme = BookTheme.MatchAppSkin;

    public IBrush CanvasBackground => BookThemeBrushes.ContentBackground(Theme);

    [ObservableProperty]
    private bool _isFontThemeOpen;

    public void LoadBook(int bookId, BookPosition? startAt = null)
    {
        ClearPageTiles();
        IsFinishStageOpen = false;
        _ = startAt;
        EndReadingSession();
        _bookId = bookId;
        _sessionEnded = false;
        _sessionMaxPage = 0;
        _finishedEmittedThisSession = false;
        _decoder?.Dispose();
        _decoder = null;
        IsCaptureMode = false;
        IsCapturesOpen = false;

        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.Include(b => b.AnnotationImages).Single(b => b.Id == bookId);
        _pdfFilePath = book.FilePath;

        BookTitle = book.Title;
        var appSettings = context.GetOrCreateAppSettings();
        HighQualityPageDisplay = appSettings.HighQualityPageDisplay;
        Theme = book.ThemeOverride ?? appSettings.BookReaderTheme;
        IsFontThemeOpen = false;
        ErrorMessage = null;
        ZoomLevel = 1.0;
        PageIndex = 0;

        AnnotationImages.Clear();
        foreach (var image in book.AnnotationImages.OrderByDescending(a => a.CreatedTime))
        {
            AnnotationImages.Add(ToSummary(image));
        }

        _decoder = Services.Reader.ReaderImagePipeline.TryOpen(book.FilePath);
        if (_decoder is null)
        {
            ErrorMessage = "Couldn't open this PDF - unsupported or a damaged file.";
            PageCount = 1;
            CurrentPage = null;
            return;
        }

        PageCount = Math.Max(1, _decoder.PageCount);
        _sessionSeriesId = book.BookSeriesId;
        _readingEventRecorder?.RecordOpened(ReadingItemType.Novel, bookId, book.BookSeriesId, publisher: null, primaryGenre: null);
        _activity.Start();
        RefreshCurrentPage();
    }

    private void EndReadingSession()
    {
        if (_bookId != 0 && !_sessionEnded)
        {
            _sessionEnded = true;
            _readingEventRecorder?.UpdateSessionPages(ReadingItemType.Novel, _bookId, _sessionMaxPage, _activity.Stop());
        }
    }

    private void EmitFinishedIfNeeded()
    {
        if (_finishedEmittedThisSession || _bookId == 0)
        {
            return;
        }

        _finishedEmittedThisSession = true;
        _readingEventRecorder?.RecordFinished(
            ReadingItemType.Novel, _bookId, _sessionSeriesId, publisher: null, primaryGenre: null,
            pagesRead: _sessionMaxPage > 0 ? _sessionMaxPage : null);
    }

    [RelayCommand]
    private void GoLeft() => ChangePage(-1);

    [RelayCommand]
    private void GoRight() => ChangePage(1);

    [RelayCommand]
    private void ZoomIn() => ZoomLevel += 0.25;

    [RelayCommand]
    private void ZoomOut() => ZoomLevel -= 0.25;

    [RelayCommand]
    private void ResetZoom() => ZoomLevel = 1.0;

    [RelayCommand]
    private void Close()
    {
        ClearPageTiles();
        EndReadingSession();
        _goBack();
    }

    [RelayCommand]
    private void ToggleCaptureMode() => IsCaptureMode = !IsCaptureMode;

    [RelayCommand]
    private void OpenCaptures() => IsCapturesOpen = true;

    [RelayCommand]
    private void CloseCaptures() => IsCapturesOpen = false;

    [RelayCommand]
    private void OpenFontTheme() => IsFontThemeOpen = true;

    [RelayCommand]
    private void CloseFontTheme()
    {
        IsFontThemeOpen = false;
        if (_bookId == 0)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.FirstOrDefault(b => b.Id == _bookId);
        if (book is not null)
        {
            book.ThemeOverride = Theme;
            context.SaveChanges();
        }
    }

    [RelayCommand]
    private void SetTheme(BookTheme theme) => Theme = theme;

    [RelayCommand]
    private void DeleteCapture(BookAnnotationImageSummary? capture)
    {
        if (capture is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var entity = context.BookAnnotationImages.FirstOrDefault(a => a.Id == capture.Id);
        if (entity is not null)
        {
            context.BookAnnotationImages.Remove(entity);
            context.SaveChanges();
        }

        try
        {
            File.Delete(capture.ImagePath);
        }
        catch (IOException)
        {
        }

        Dispatcher.UIThread.Post(() => AnnotationImages.Remove(capture));
    }

    public void CaptureRegion(Rect fractionalRect)
    {
        if (CurrentPage is null)
        {
            return;
        }

        string destinationDirectory = Paperbunkr.Data.AppDataPaths.Combine("annotations");
        string imagePath = BookAnnotationCaptureService.CropAndSave(
            CurrentPage, fractionalRect.X, fractionalRect.Y, fractionalRect.Width, fractionalRect.Height, destinationDirectory);

        using var context = PaperbunkrDb.CreateContext();
        var entity = new BookAnnotationImage
        {
            BookId = _bookId,
            PageIndex = PageIndex,
            RectX = fractionalRect.X,
            RectY = fractionalRect.Y,
            RectWidth = fractionalRect.Width,
            RectHeight = fractionalRect.Height,
            ImagePath = imagePath,
            CreatedTime = DateTime.UtcNow,
        };
        context.BookAnnotationImages.Add(entity);
        context.SaveChanges();

        AnnotationImages.Insert(0, ToSummary(entity));
    }

    private static BookAnnotationImageSummary ToSummary(BookAnnotationImage image) => new()
    {
        Id = image.Id,
        PageIndex = image.PageIndex,
        ImagePath = image.ImagePath,
        Note = image.Note,
        CreatedTime = image.CreatedTime,
    };

    private void ChangePage(int delta)
    {
        if (_decoder is null)
        {
            return;
        }

        int next = Math.Clamp(PageIndex + delta, 0, PageCount - 1);
        if (next == PageIndex)
        {
            if (delta > 0 && PageIndex >= PageCount - 1)
            {
                EmitFinishedIfNeeded();
                ShowFinishStage();
            }

            return;
        }

        PageIndex = next;
        if (PageIndex > _sessionMaxPage)
        {
            _sessionMaxPage = PageIndex;
        }

        if (PageIndex >= PageCount - 1 && PageCount > 1)
        {
            EmitFinishedIfNeeded();
        }

        RefreshCurrentPage();
    }

    private void RefreshCurrentPage()
    {
        if (_decoder is Services.Reader.IReaderPageSource pipeline)
        {
            pipeline.SetVirtualizationWindow(PageIndex - 1, PageIndex + 1);
        }

        CurrentPage = _decoder?.GetPage(PageIndex);
        ZoomLevel = 1.0;
        OnPropertyChanged(nameof(ProgressFraction));
    }
}
