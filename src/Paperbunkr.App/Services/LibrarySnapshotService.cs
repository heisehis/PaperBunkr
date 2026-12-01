using System;
using System.Linq;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public class LibrarySnapshotService
{
    public (int TotalOwned, int Backlog) Capture(PaperbunkrDbContext context)
    {
        var local = context.Issues.Where(i => i.RemoteSourceId == null).ToList();
        int total = local.Count;
        int backlog = local.Count(i => i.IsUnread());
        var books = context.Books.Select(b => new { b.Status, b.LastProgressionFraction }).ToList();
        int bookBacklog = books.Count(b => b.Status is BookReadingStatus.Unread or BookReadingStatus.WantToRead && (b.LastProgressionFraction ?? 0) <= 0);

        var today = DateOnly.FromDateTime(DateTime.Now);
        var row = context.LibrarySnapshots.FirstOrDefault(s => s.SnapshotDate == today);
        if (row is null)
        {
            row = new LibrarySnapshot { SnapshotDate = today };
            context.LibrarySnapshots.Add(row);
        }

        row.TotalOwnedComics = total;
        row.BacklogComics = backlog;
        row.TotalOwnedBooks = books.Count;
        row.BacklogBooks = bookBacklog;
        context.SaveChanges();

        return (total, backlog);
    }
}
