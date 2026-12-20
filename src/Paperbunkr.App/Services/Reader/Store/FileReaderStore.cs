using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia.Media.Imaging;
using cYo.Projects.ComicRack.Engine;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.Reader.Store;

public sealed class FileReaderStore : IReaderStore
{
    private readonly RecentReaderFiles _recent;
    private readonly AppSettings _settings;
    private readonly List<string> _paths;
    private readonly Dictionary<int, Issue> _books = new();
    private readonly int? _startPage;
    private readonly ReadingMode? _startDirection;
    private readonly string _openedPath;
    private readonly bool _provisional;
    private readonly object _lock = new();
    private ReadingMode? _sessionDirection;
    private PageLayoutMode? _sessionLayout;

    public FileReaderStore(string filePath, AppSettings? settings = null, RecentReaderFiles? recent = null, int? startPage = null, ReadingMode? startDirection = null, bool provisional = false)
    {
        _provisional = provisional;
        _openedPath = Path.GetFullPath(filePath);
        _recent = recent ?? new RecentReaderFiles();
        _settings = settings ?? new AppSettings();
        _settings.OpenLastPage = true;
        _startPage = startPage;
        _startDirection = startDirection;
        _paths = Siblings(_openedPath);
    }

    public ReaderFeatures Features => ReaderFeatures.None;

    public int OpenedId => IdOf(_openedPath);

    public string PathOf(int issueId) => _paths[-issueId - 1];

    private int IdOf(string path) => -(_paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) + 1);

    private static List<string> Siblings(string openedPath)
    {
        var extensions = QuickReaderFormats.Extensions;
        var comparer = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        var files = new List<string>();
        try
        {
            string? folder = Path.GetDirectoryName(openedPath);
            if (folder is not null)
            {
                files = Directory.EnumerateFiles(folder)
                    .Where(f => extensions.Contains(Path.GetExtension(f)))
                    .OrderBy(f => Path.GetFileName(f), comparer)
                    .ToList();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DiagnosticsService.LogMilestone($"Folder not listed: {ex.Message}");
        }

        if (!files.Any(f => string.Equals(f, openedPath, StringComparison.OrdinalIgnoreCase)))
        {
            files.Add(openedPath);
        }

        return files;
    }

    private Issue? Book(int issueId)
    {
        lock (_lock)
        {
            return BuildBook(issueId);
        }
    }

    private Issue? BuildBook(int issueId)
    {
        int index = -issueId - 1;
        if (index < 0 || index >= _paths.Count)
        {
            return null;
        }

        if (_books.TryGetValue(issueId, out var cached))
        {
            return cached;
        }

        string path = _paths[index];
        var info = new FileInfo(path);
        var nameInfo = ComicNameInfo.FromFilePath(path);
        var embedded = info.Exists ? EmbeddedComicInfoReader.TryRead(path) : null;

        string name = !string.IsNullOrWhiteSpace(embedded?.Series) ? embedded.Series.Trim()
            : !string.IsNullOrWhiteSpace(nameInfo.Series) ? nameInfo.Series.Trim()
            : Path.GetFileNameWithoutExtension(path);
        var series = new Series { Id = issueId, Name = name };
        var issue = new Issue
        {
            Id = issueId,
            SeriesId = issueId,
            Series = series,
            FilePath = path,
            FileSize = info.Exists ? info.Length : 0,
        };

        if (embedded is not null)
        {
            CeLibraryMigrator.MapStoryFields(embedded, issue);
            if (embedded.Manga != cYo.Projects.ComicRack.Engine.MangaYesNo.Unknown)
            {
                var (contentType, readingMode) = CeLibraryMigrator.MapMangaField(embedded.Manga);
                series.ContentType = contentType;
                series.ReadingMode = readingMode;
            }
        }

        if (string.IsNullOrWhiteSpace(issue.Number) && !string.IsNullOrWhiteSpace(nameInfo.Number))
        {
            issue.Number = nameInfo.Number;
        }

        bool opened = string.Equals(path, _openedPath, StringComparison.OrdinalIgnoreCase);
        var remembered = _provisional ? null : _recent.Find(path, issue.FileSize ?? 0);
        issue.LastPageRead = remembered?.Page ?? (opened ? _startPage : null) ?? 0;
        if ((remembered?.Direction ?? (opened ? _startDirection : null) ?? _sessionDirection) is { } direction)
        {
            series.ReadingMode = direction;
        }

        issue.PageFitModeOverride = remembered?.Fit;
        issue.PageLayoutModeOverride = remembered?.Layout ?? _sessionLayout;
        _books[issueId] = issue;
        return issue;
    }

    private void Remember(Issue issue)
    {
        if (_provisional || issue.FilePath is not { } path)
        {
            return;
        }

        lock (_lock)
        {
            _recent.Save(new RecentReaderFile(
                path,
                issue.FileSize ?? 0,
                issue.LastPageRead ?? 0,
                issue.Series?.ReadingMode,
                issue.PageFitModeOverride,
                issue.PageLayoutModeOverride ?? issue.Series?.PageLayoutMode,
                DateTime.UtcNow));
        }
    }

    public IReaderBookSession? OpenBook(int issueId) => Book(issueId) is { } issue ? new Session(this, issue) : null;

    public IReaderBookSession? OpenFirstBook() => OpenBook(OpenedId);

    public ReaderDisplayState ReadDisplay(int? issueId, int? seriesId, int? sessionProfileId)
    {
        var issue = issueId is int iid ? Book(iid) : null;
        return new ReaderDisplayState(_settings, issue, issue?.Series, new ReaderProfileSelector.Context(null, null, false, _settings));
    }

    public AppSettings ReadSettings() => _settings;

    public void UpdateSettings(Action<AppSettings> apply) => apply(_settings);

    public Issue? FindIssue(int issueId) => Book(issueId);

    public Series? FindSeries(int seriesId) => Book(seriesId)?.Series;

    public string? SeriesName(int seriesId) => FindSeries(seriesId)?.Name;

    public bool UpdateIssue(int issueId, Action<Issue> apply)
    {
        if (Book(issueId) is not { } issue)
        {
            return false;
        }

        apply(issue);
        Remember(issue);
        return true;
    }

    public bool UpdateSeries(int seriesId, Action<Series> apply)
    {
        if (Book(seriesId) is not { Series: { } series } issue)
        {
            return false;
        }

        var directionBefore = series.ReadingMode;
        var layoutBefore = series.PageLayoutMode;
        apply(series);
        issue.PageLayoutModeOverride = series.PageLayoutMode ?? issue.PageLayoutModeOverride;
        if (series.ReadingMode != directionBefore)
        {
            _sessionDirection = series.ReadingMode;
        }

        if (series.PageLayoutMode != layoutBefore)
        {
            _sessionLayout = series.PageLayoutMode;
        }
        Remember(issue);
        return true;
    }

    public ReadingOrderStep? ResolveNeighbour(int issueId, int? seriesId, int? readingListId, bool forward, int? storyEventId, ReadingQueue? queue)
    {
        int index = -issueId - 1;
        int target = index + (forward ? 1 : -1);
        if (Book(issueId) is not { } from || Book(-(target + 1)) is not { } to)
        {
            return null;
        }

        return new ReadingOrderStep(from, to, target + 1, _paths.Count, "Folder");
    }

    public Bitmap? CoverFor(Issue issue) =>
        issue.FilePath is { } path ? PageDecodeCore.DecodeSinglePageToWidth(path, 0, 240) : null;

    public bool TryPromotePageToCover(int issueId, int pageNumber) => false;

    public void RegenerateCover(int issueId)
    {
    }

    public IssuePage? FindPage(int issueId, int pageNumber) => null;

    public IssuePage? SavePage(int issueId, int pageNumber, PageType type, int rotation, PageSpreadPosition spread) => null;

    public void SetCropMode(int issueId, int pageNumber, PageCropMode mode)
    {
    }

    public PageReportUndo? ReportPage(int issueId, int pageNumber, PageReportReason reason) => null;

    public void UndoPageReport(PageReportUndo undo)
    {
    }

    public IssueBookmark AddBookmark(int issueId, int pageNumber, string label) => throw new NotSupportedException();

    public void DeleteBookmark(int bookmarkId)
    {
    }

    public void RenameBookmark(int bookmarkId, string label)
    {
    }

    public PageNote SaveNote(int issueId, int pageNumber, string text) => throw new NotSupportedException();

    public void DeleteNote(int issueId, int pageNumber)
    {
    }

    public void AddClip(PageClip clip) => throw new NotSupportedException();

    public void DeleteClip(int clipId)
    {
    }

    public bool SetClipCaption(int clipId, string? caption) => false;

    private sealed class Session(FileReaderStore store, Issue issue) : IReaderBookSession
    {
        public Issue Issue => issue;

        public Series Series => issue.Series!;

        public AppSettings Settings => store._settings;

        public void Save() => store.Remember(issue);

        public IReadOnlyList<string> Tags(IssueTagField field) => Array.Empty<string>();

        public ReadingContext? ResolveContext(int? readingListId, int? storyEventId, ReadingQueue? queue) => null;

        public NextInOrderInfo? NextInOrder(int issueId) => null;

        public ReaderProfileSelector.Context ResolveProfile(int? sessionProfileId) => new(null, null, false, store._settings);

        public IReadOnlyList<IssueBookmark> Bookmarks() => Array.Empty<IssueBookmark>();

        public IReadOnlyList<PageNote> Notes() => Array.Empty<PageNote>();

        public IReadOnlyList<PageClip> Clips() => Array.Empty<PageClip>();

        public IReadOnlyList<IssuePage> Pages() => Array.Empty<IssuePage>();

        public IReadOnlyDictionary<int, PageCropMode> CropOverrides() => new Dictionary<int, PageCropMode>();

        public void Dispose()
        {
        }
    }
}
