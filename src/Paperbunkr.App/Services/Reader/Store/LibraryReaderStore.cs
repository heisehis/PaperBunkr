using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Media.Imaging;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.Reader.Store;

public sealed class LibraryReaderStore : IReaderStore
{
    public static LibraryReaderStore Instance { get; } = new();

    public ReaderFeatures Features => ReaderFeatures.All;

    private static PaperbunkrDbContext Open() => PaperbunkrDb.CreateContext(includeRemote: true);

    public void Prepare(int issueId)
    {
        using var session = OpenBook(issueId);
        if (session is null)
        {
            return;
        }

        _ = session.Settings;
        session.ResolveProfile(null);
        session.ResolveContext(null, null, null);
        session.Tags(IssueTagField.Genre);
        session.Bookmarks();
        session.Notes();
        session.Clips();
        session.Pages();
        session.CropOverrides();
        ReadDisplay(issueId, session.Series.Id, null);
    }

    public IReaderBookSession? OpenBook(int issueId)
    {
        var context = Open();
        var issue = context.Issues.Include(i => i.Series).Include(i => i.MetadataProposals).FirstOrDefault(i => i.Id == issueId);
        if (issue?.Series is null)
        {
            context.Dispose();
            return null;
        }

        return new Session(context, issue, issue.Series);
    }

    public IReaderBookSession? OpenFirstBook()
    {
        var context = Open();
        var series = context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals).OrderBy(s => s.SortName ?? s.Name).FirstOrDefault();
        var issue = series?.Issues.OrderByNumber().FirstOrDefault();
        if (series is null || issue is null)
        {
            context.Dispose();
            return null;
        }

        return new Session(context, issue, series);
    }

    public ReaderDisplayState ReadDisplay(int? issueId, int? seriesId, int? sessionProfileId)
    {
        using var context = Open();
        var settings = context.GetOrCreateAppSettings();
        var series = seriesId is int sid ? context.Series.Find(sid) : null;
        var issue = issueId is int iid ? context.Issues.Find(iid) : null;
        return new ReaderDisplayState(settings, issue, series, ReaderProfileSelector.Resolve(context, series, settings, sessionProfileId));
    }

    public AppSettings ReadSettings()
    {
        using var context = Open();
        return context.GetOrCreateAppSettings();
    }

    public void UpdateSettings(Action<AppSettings> apply)
    {
        using var context = Open();
        apply(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    public Issue? FindIssue(int issueId)
    {
        using var context = Open();
        return context.Issues.Find(issueId);
    }

    public Series? FindSeries(int seriesId)
    {
        using var context = Open();
        return context.Series.Find(seriesId);
    }

    public string? SeriesName(int seriesId)
    {
        using var context = Open();
        return context.Series.Where(s => s.Id == seriesId).Select(s => s.Name).FirstOrDefault();
    }

    public bool UpdateIssue(int issueId, Action<Issue> apply)
    {
        using var context = Open();
        if (context.Issues.Find(issueId) is not { } issue)
        {
            return false;
        }

        apply(issue);
        context.SaveChanges();
        return true;
    }

    public bool UpdateSeries(int seriesId, Action<Series> apply)
    {
        using var context = Open();
        if (context.Series.Find(seriesId) is not { } series)
        {
            return false;
        }

        apply(series);
        context.SaveChanges();
        return true;
    }

    public ReadingOrderStep? ResolveNeighbour(int issueId, int? seriesId, int? readingListId, bool forward, int? storyEventId, ReadingQueue? queue)
    {
        using var context = Open();
        return ReadingOrderResolver.ResolveNeighbour(context, issueId, seriesId, readingListId, forward, storyEventId, queue);
    }

    public Bitmap? CoverFor(Issue issue) => CoverImageCache.Get(issue.Id, issue.FilePath, issue.FileSize);

    public bool TryPromotePageToCover(int issueId, int pageNumber)
    {
        using var context = Open();
        var issue = context.Issues.Find(issueId);
        return issue is not null
            && !string.IsNullOrWhiteSpace(issue.FilePath)
            && new CoverThumbnailService().TrySetIssueCoverPage(issueId, issue.FilePath, pageNumber);
    }

    public void RegenerateCover(int issueId)
    {
        using var context = Open();
        var issue = context.Issues.Find(issueId);
        if (issue is null || string.IsNullOrWhiteSpace(issue.FilePath))
        {
            return;
        }

        if (new CoverThumbnailService().TryGenerateThumbnail(issueId, issue.FilePath, issue.FileSize, force: true))
        {
            CoverImageCache.InvalidateMemoryOnly(issueId.ToString(CultureInfo.InvariantCulture));
        }
    }

    public IssuePage? FindPage(int issueId, int pageNumber)
    {
        using var context = Open();
        return context.IssuePages.FirstOrDefault(p => p.IssueId == issueId && p.PageNumber == pageNumber);
    }

    public IssuePage? SavePage(int issueId, int pageNumber, PageType type, int rotation, PageSpreadPosition spread)
    {
        using var context = Open();
        var row = context.IssuePages.FirstOrDefault(p => p.IssueId == issueId && p.PageNumber == pageNumber);
        if (type == PageType.Story && rotation == 0 && spread == PageSpreadPosition.Default)
        {
            if (row is not null)
            {
                context.IssuePages.Remove(row);
                context.SaveChanges();
            }

            return null;
        }

        if (row is null)
        {
            row = new IssuePage { IssueId = issueId, PageNumber = pageNumber };
            context.IssuePages.Add(row);
        }

        row.PageType = type;
        row.RotationDegrees = rotation;
        row.SpreadPosition = spread == PageSpreadPosition.Default ? null : spread;
        context.SaveChanges();
        return row;
    }

    public void SetCropMode(int issueId, int pageNumber, PageCropMode mode)
    {
        using var context = Open();
        var row = context.PageCropOverrides.FirstOrDefault(o => o.IssueId == issueId && o.PageNumber == pageNumber);
        if (mode == PageCropMode.Auto)
        {
            if (row is not null)
            {
                context.PageCropOverrides.Remove(row);
            }
        }
        else if (row is null)
        {
            context.PageCropOverrides.Add(new PageCropOverride { IssueId = issueId, PageNumber = pageNumber, Mode = mode });
        }
        else
        {
            row.Mode = mode;
        }

        context.SaveChanges();
    }

    public PageReportUndo? ReportPage(int issueId, int pageNumber, PageReportReason reason)
    {
        using var context = Open();
        return PageReportService.Upsert(context, issueId, pageNumber, reason);
    }

    public void UndoPageReport(PageReportUndo undo)
    {
        using var context = Open();
        PageReportService.Undo(context, undo);
    }

    public IssueBookmark AddBookmark(int issueId, int pageNumber, string label)
    {
        using var context = Open();
        var bookmark = new IssueBookmark { IssueId = issueId, PageNumber = pageNumber, Label = label, CreatedTime = DateTime.UtcNow };
        context.IssueBookmarks.Add(bookmark);
        context.SaveChanges();
        return bookmark;
    }

    public void DeleteBookmark(int bookmarkId)
    {
        using var context = Open();
        if (context.IssueBookmarks.Find(bookmarkId) is { } row)
        {
            context.IssueBookmarks.Remove(row);
            context.SaveChanges();
        }
    }

    public void RenameBookmark(int bookmarkId, string label)
    {
        using var context = Open();
        if (context.IssueBookmarks.Find(bookmarkId) is { } row)
        {
            row.Label = label;
            context.SaveChanges();
        }
    }

    public PageNote SaveNote(int issueId, int pageNumber, string text)
    {
        using var context = Open();
        var row = context.PageNotes.FirstOrDefault(n => n.IssueId == issueId && n.PageNumber == pageNumber);
        if (row is null)
        {
            row = new PageNote { IssueId = issueId, PageNumber = pageNumber, CreatedTime = DateTime.UtcNow };
            context.PageNotes.Add(row);
        }

        row.Text = text;
        row.ModifiedTime = DateTime.UtcNow;
        context.SaveChanges();
        return row;
    }

    public void DeleteNote(int issueId, int pageNumber)
    {
        using var context = Open();
        if (context.PageNotes.FirstOrDefault(n => n.IssueId == issueId && n.PageNumber == pageNumber) is { } row)
        {
            context.PageNotes.Remove(row);
            context.SaveChanges();
        }
    }

    public void AddClip(PageClip clip)
    {
        using var context = Open();
        context.PageClips.Add(clip);
        context.SaveChanges();
    }

    public void DeleteClip(int clipId)
    {
        using var context = Open();
        if (context.PageClips.FirstOrDefault(c => c.Id == clipId) is { } row)
        {
            context.PageClips.Remove(row);
            context.SaveChanges();
        }
    }

    public bool SetClipCaption(int clipId, string? caption)
    {
        using var context = Open();
        var row = context.PageClips.FirstOrDefault(c => c.Id == clipId);
        if (row is null || row.Caption == caption)
        {
            return false;
        }

        row.Caption = caption;
        context.SaveChanges();
        return true;
    }

    private sealed class Session(PaperbunkrDbContext context, Issue issue, Series series) : IReaderBookSession
    {
        private AppSettings? _settings;

        public Issue Issue => issue;

        public Series Series => series;

        public AppSettings Settings => _settings ??= context.GetOrCreateAppSettings();

        public void Save() => context.SaveChanges();

        public IReadOnlyList<string> Tags(IssueTagField field) =>
            context.IssueTags.Where(t => t.IssueId == issue.Id && t.Field == field).Select(t => t.Value).ToList();

        public ReadingContext? ResolveContext(int? readingListId, int? storyEventId, ReadingQueue? queue) =>
            ReadingOrderResolver.ResolveContext(context, issue.Id, readingListId, storyEventId, queue);

        public NextInOrderInfo? NextInOrder(int issueId)
        {
            var next = context.Issues.Where(i => i.Id == issueId)
                .Select(i => new { i.Id, i.FilePath, i.FileSize, i.Number, i.PageCount, SeriesName = i.Series!.Name })
                .FirstOrDefault();
            return next is null
                ? null
                : new NextInOrderInfo(next.SeriesName, next.Number, next.PageCount, CoverImageCache.Get(next.Id, next.FilePath, next.FileSize));
        }

        public ReaderProfileSelector.Context ResolveProfile(int? sessionProfileId) =>
            ReaderProfileSelector.Resolve(context, series, Settings, sessionProfileId);

        public IReadOnlyList<IssueBookmark> Bookmarks() =>
            context.IssueBookmarks.Where(b => b.IssueId == issue.Id).OrderBy(b => b.PageNumber).ToList();

        public IReadOnlyList<PageNote> Notes() => context.PageNotes.Where(n => n.IssueId == issue.Id).ToList();

        public IReadOnlyList<PageClip> Clips() =>
            context.PageClips.Where(c => c.IssueId == issue.Id).OrderBy(c => c.PageNumber).ThenBy(c => c.CreatedTime).ToList();

        public IReadOnlyList<IssuePage> Pages() => context.IssuePages.Where(p => p.IssueId == issue.Id).ToList();

        public IReadOnlyDictionary<int, PageCropMode> CropOverrides() =>
            context.PageCropOverrides.Where(o => o.IssueId == issue.Id).ToDictionary(o => o.PageNumber, o => o.Mode);

        public void Dispose() => context.Dispose();
    }
}
