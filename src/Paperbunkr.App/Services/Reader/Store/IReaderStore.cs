using System;
using System.Collections.Generic;
using Avalonia.Media.Imaging;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.Reader.Store;

[Flags]
public enum ReaderFeatures
{
    None = 0,
    Annotations = 1,
    Profiles = 2,
    PageOverrides = 4,
    PageReports = 8,
    Info = 16,
    Library = 32,
    All = Annotations | Profiles | PageOverrides | PageReports | Info | Library,
}

public sealed record NextInOrderInfo(string SeriesName, string? Number, int? PageCount, Bitmap? Cover);

public sealed record ReaderDisplayState(AppSettings Settings, Issue? Issue, Series? Series, ReaderProfileSelector.Context Profile);

public interface IReaderBookSession : IDisposable
{
    Issue Issue { get; }

    Series Series { get; }

    AppSettings Settings { get; }

    void Save();

    IReadOnlyList<string> Tags(IssueTagField field);

    ReadingContext? ResolveContext(int? readingListId, int? storyEventId, ReadingQueue? queue);

    NextInOrderInfo? NextInOrder(int issueId);

    ReaderProfileSelector.Context ResolveProfile(int? sessionProfileId);

    IReadOnlyList<IssueBookmark> Bookmarks();

    IReadOnlyList<PageNote> Notes();

    IReadOnlyList<PageClip> Clips();

    IReadOnlyList<IssuePage> Pages();

    IReadOnlyDictionary<int, PageCropMode> CropOverrides();
}

public interface IReaderStore
{
    ReaderFeatures Features { get; }

    IReaderBookSession? OpenBook(int issueId);

    IReaderBookSession? OpenFirstBook();

    ReaderDisplayState ReadDisplay(int? issueId, int? seriesId, int? sessionProfileId);

    AppSettings ReadSettings();

    void UpdateSettings(Action<AppSettings> apply);

    Issue? FindIssue(int issueId);

    Series? FindSeries(int seriesId);

    string? SeriesName(int seriesId);

    bool UpdateIssue(int issueId, Action<Issue> apply);

    bool UpdateSeries(int seriesId, Action<Series> apply);

    ReadingOrderStep? ResolveNeighbour(int issueId, int? seriesId, int? readingListId, bool forward, int? storyEventId, ReadingQueue? queue);

    Bitmap? CoverFor(Issue issue);

    bool TryPromotePageToCover(int issueId, int pageNumber);

    void RegenerateCover(int issueId);

    IssuePage? FindPage(int issueId, int pageNumber);

    IssuePage? SavePage(int issueId, int pageNumber, PageType type, int rotation, PageSpreadPosition spread);

    void SetCropMode(int issueId, int pageNumber, PageCropMode mode);

    PageReportUndo? ReportPage(int issueId, int pageNumber, PageReportReason reason);

    void UndoPageReport(PageReportUndo undo);

    IssueBookmark AddBookmark(int issueId, int pageNumber, string label);

    void DeleteBookmark(int bookmarkId);

    void RenameBookmark(int bookmarkId, string label);

    PageNote SaveNote(int issueId, int pageNumber, string text);

    void DeleteNote(int issueId, int pageNumber);

    void AddClip(PageClip clip);

    void DeleteClip(int clipId);

    bool SetClipCaption(int clipId, string? caption);
}
