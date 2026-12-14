using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.History;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public sealed class ReadingEventRecorder : IReadingEventRecorder
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public ReadingEventRecorder(Func<PaperbunkrDbContext>? contextFactory = null)
    {
        _contextFactory = contextFactory ?? PaperbunkrDb.CreateContext;
    }

    public event Action? ReadingEventRecorded;

    public void RecordOpened(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre)
        => Insert(new ReadingEvent
        {
            ItemType = itemType,
            ItemId = itemId,
            Kind = ReadingEventKind.Opened,
            TimestampUtc = DateTime.UtcNow,
            SeriesId = seriesId,
            Publisher = publisher,
            PrimaryGenre = primaryGenre,
        });

    public event Action<ReadingEvent>? ReadingFinished;

    public void RecordFinished(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre, int? pagesRead)
    {
        var finished = new ReadingEvent
        {
            ItemType = itemType,
            ItemId = itemId,
            Kind = ReadingEventKind.Finished,
            TimestampUtc = DateTime.UtcNow,
            PagesRead = pagesRead is > 0 ? pagesRead : null,
            SeriesId = seriesId,
            Publisher = publisher,
            PrimaryGenre = primaryGenre,
        };

        Insert(finished);

        try
        {
            ReadingFinished?.Invoke(finished);
        }
        catch (Exception)
        {
        }
    }

    public void UpdateSessionPages(ReadingItemType itemType, int itemId, int pagesRead) =>
        UpdateSessionPages(itemType, itemId, pagesRead, activeSeconds: null);

    public void UpdateSessionPages(ReadingItemType itemType, int itemId, int pagesRead, int? activeSeconds)
    {
        if (pagesRead <= 0)
        {
            return;
        }

        using var context = _contextFactory();
        var row = context.ReadingEvents
            .Where(e => e.ItemType == itemType && e.ItemId == itemId
                        && e.Kind == ReadingEventKind.Opened && e.PagesRead == null)
            .OrderByDescending(e => e.TimestampUtc)
            .ThenByDescending(e => e.Id)
            .FirstOrDefault();

        if (row is null)
        {
            return;
        }

        row.PagesRead = pagesRead;
        row.ActiveSeconds = activeSeconds is > 0 ? activeSeconds : null;
        context.SaveChanges();
        ReadingEventRecorded?.Invoke();
    }

    public void HideFromHistory(ReadingHistoryGroupKey? group)
    {
        using var context = _contextFactory();
        VisibleRows(context, group).ExecuteUpdate(setters => setters.SetProperty(e => e.HiddenFromHistory, true));
        ReadingEventRecorded?.Invoke();
    }

    public IReadOnlyList<int> VisibleHistoryEventIds(ReadingHistoryGroupKey? group)
    {
        using var context = _contextFactory();
        return VisibleRows(context, group).Select(e => e.Id).ToList();
    }

    public void RestoreToHistory(IReadOnlyList<int> eventIds)
    {
        if (eventIds.Count == 0)
        {
            return;
        }

        using var context = _contextFactory();
        foreach (var chunk in eventIds.Chunk(500))
        {
            context.ReadingEvents.Where(e => chunk.Contains(e.Id))
                .ExecuteUpdate(setters => setters.SetProperty(e => e.HiddenFromHistory, false));
        }

        ReadingEventRecorded?.Invoke();
    }

    private static IQueryable<ReadingEvent> VisibleRows(PaperbunkrDbContext context, ReadingHistoryGroupKey? group)
    {
        var rows = context.ReadingEvents.Where(e => !e.HiddenFromHistory);
        return group switch
        {
            null => rows,
            { Kind: ReadingHistoryGroupKind.ComicSeries } => rows.Where(e => e.ItemType == ReadingItemType.Comic && e.SeriesId == group.Id),
            { Kind: ReadingHistoryGroupKind.BookSeries } => rows.Where(e => e.ItemType == ReadingItemType.Novel && e.SeriesId == group.Id),
            _ => rows.Where(e => e.ItemType == ReadingItemType.Novel && e.SeriesId == null && e.ItemId == group.Id),
        };
    }

    private void Insert(ReadingEvent readingEvent)
    {
        using var context = _contextFactory();
        FillHistorySnapshot(context, readingEvent);
        context.ReadingEvents.Add(readingEvent);
        context.SaveChanges();
        ReadingEventRecorded?.Invoke();
    }

    private static void FillHistorySnapshot(PaperbunkrDbContext context, ReadingEvent readingEvent)
    {
        try
        {
            if (readingEvent.ItemType == ReadingItemType.Comic)
            {
                var issue = context.Issues.IgnoreQueryFilters().AsNoTracking()
                    .Include(i => i.Series)
                    .Include(i => i.MetadataProposals)
                    .FirstOrDefault(i => i.Id == readingEvent.ItemId);
                if (issue is not null)
                {
                    readingEvent.SeriesTitle = issue.Series?.Name;
                    readingEvent.ItemLabel = ReadingHistoryLabels.IssueLabel(issue);
                }
            }
            else
            {
                var book = context.Books.AsNoTracking().Include(b => b.BookSeries).FirstOrDefault(b => b.Id == readingEvent.ItemId);
                if (book is not null)
                {
                    readingEvent.SeriesTitle = ReadingHistoryLabels.BookGroupTitle(book, book.BookSeries);
                    readingEvent.ItemLabel = ReadingHistoryLabels.BookLabel(book, book.BookSeries);
                }
            }
        }
        catch (Exception)
        {
        }
    }
}
