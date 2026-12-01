using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ContinueReadingCandidate(Series Series, Issue ResumeIssue);

public sealed record ResumeCandidate(Series? Series, Issue? ResumeIssue, Book? Book, DateTime LastTouchUtc)
{
    public bool IsBook => Book is not null;
}

public sealed record HomeAttention(int SeriesId, string SeriesName, string Headline, string Reason, int? ResumeIssueId, string ActionLabel);

public static class HomeFeedResolver
{
    public static IReadOnlyList<ContinueReadingCandidate> GetContinueReading(PaperbunkrDbContext context, int limit = 10)
    {
        var series = context.Series.Include(s => s.Issues)
            .Where(s => s.ReadingStatus != ReadingStatus.Dropped)
            .ToList();

        var candidates = new List<ContinueReadingCandidate>();
        foreach (var s in series)
        {
            var resumeIssue = s.Issues
                .Where(i => i.IsInProgress())
                .OrderByDescending(i => i.OpenedTime)
                .FirstOrDefault();

            if (resumeIssue is not null)
            {
                candidates.Add(new ContinueReadingCandidate(s, resumeIssue));
            }
        }

        return candidates
            .OrderByDescending(c => c.ResumeIssue.OpenedTime)
            .Take(limit)
            .ToList();
    }

    public static IReadOnlyList<Series> GetRecentlyAdded(PaperbunkrDbContext context, int limit = 10)
    {
        return context.Series.Include(s => s.Issues)
            .ToList()
            .Where(s => s.Issues.Count > 0)
            .OrderByDescending(s => s.Issues.Max(i => i.AddedTime))
            .Take(limit)
            .ToList();
    }

    public static IReadOnlyList<int> GetRecentlyOpenedSeriesIds(PaperbunkrDbContext context, int count = 3)
    {
        return context.Series.Include(s => s.Issues)
            .ToList()
            .Where(s => s.Issues.Any(i => i.OpenedTime is not null))
            .OrderByDescending(s => s.Issues.Max(i => i.OpenedTime))
            .Take(count)
            .Select(s => s.Id)
            .ToList();
    }

    public static IReadOnlyList<Issue> GetSpotlightPicks(PaperbunkrDbContext context, Random random, int count = 6,
        DateTime nowUtc = default, int newArrivalSlots = 2, int newArrivalDays = 14)
    {
        if (nowUtc == default)
        {
            nowUtc = DateTime.UtcNow;
        }

        var allIssues = context.Issues.Include(i => i.Series).Include(i => i.Tags).ToList();
        var candidates = allIssues.Where(i => i.IsUnread()).ToList();
        if (candidates.Count == 0)
        {
            return Array.Empty<Issue>();
        }

        DateTime cutoff = nowUtc.AddDays(-newArrivalDays);
        var newArrivals = candidates
            .Where(i => i.AddedTime is DateTime added && added >= cutoff)
            .GroupBy(i => i.SeriesId)
            .Select(g => g.OrderByDescending(i => i.AddedTime).First())
            .OrderByDescending(i => i.AddedTime)
            .Take(Math.Max(0, Math.Min(newArrivalSlots, count)))
            .ToList();
        var usedSeries = newArrivals.Select(i => i.SeriesId).ToHashSet();

        var genreFrequency = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var issue in allIssues.Where(i => i.HasBeenRead()))
        {
            foreach (string token in TextTokenizer.Tokenize(issue.JoinedGenre()))
            {
                genreFrequency[token] = genreFrequency.GetValueOrDefault(token) + 1;
            }
        }

        var remaining = candidates
            .Where(c => !usedSeries.Contains(c.SeriesId))
            .Select(c => (Issue: c, Weight: TextTokenizer.Tokenize(c.JoinedGenre()).Sum(g => genreFrequency.GetValueOrDefault(g))))
            .ToList();

        var weighted = new List<Issue>();
        while (weighted.Count + newArrivals.Count < count && remaining.Count > 0)
        {
            int totalWeight = remaining.Sum(x => x.Weight);
            int index;
            if (totalWeight > 0)
            {
                int roll = random.Next(totalWeight);
                int cumulative = 0;
                index = remaining.Count - 1;
                for (int i = 0; i < remaining.Count; i++)
                {
                    cumulative += remaining[i].Weight;
                    if (roll < cumulative)
                    {
                        index = i;
                        break;
                    }
                }
            }
            else
            {
                index = random.Next(remaining.Count);
            }

            var pick = remaining[index].Issue;
            weighted.Add(pick);
            remaining.RemoveAll(x => x.Issue.SeriesId == pick.SeriesId);
        }

        var picks = new List<Issue>(weighted.Count + newArrivals.Count);
        for (int i = 0; i < Math.Max(weighted.Count, newArrivals.Count); i++)
        {
            if (i < weighted.Count)
            {
                picks.Add(weighted[i]);
            }

            if (i < newArrivals.Count)
            {
                picks.Add(newArrivals[i]);
            }
        }

        return picks;
    }

    public static ReadingList? GetReadingListSpotlight(PaperbunkrDbContext context, Random random)
    {
        var lists = context.ReadingLists
            .Include(l => l.Items).ThenInclude(item => item.Issue!).ThenInclude(i => i.Series)
            .Include(l => l.Items).ThenInclude(item => item.Issue!).ThenInclude(i => i.Tags)
            .ToList();

        var candidates = lists
            .Where(l => l.Items.Any(item => item.Issue is not null && item.Issue.IsUnread()))
            .ToList();

        return candidates.Count == 0 ? null : candidates[random.Next(candidates.Count)];
    }

    public static IReadOnlyList<Book> GetContinueReadingBooks(PaperbunkrDbContext context, int limit = 10)
    {
        return context.Books
            .Include(b => b.BookSeries)
            .Where(b => b.LastOpenedTime != null
                        && b.Status != BookReadingStatus.Finished
                        && (b.LastChapterIndex > 0 || !string.IsNullOrEmpty(b.LastBlockId)))
            .OrderByDescending(b => b.LastOpenedTime)
            .Take(limit)
            .ToList();
    }

    public static IReadOnlyList<Book> GetUpNextBooksInSeries(PaperbunkrDbContext context, int limit = 10)
    {
        var books = context.Books.AsNoTracking().Include(b => b.BookSeries).Where(b => b.BookSeriesId != null).ToList();
        var picks = new List<(Book Book, DateTime LastFinished)>();

        foreach (var series in books.GroupBy(b => b.BookSeriesId))
        {
            var members = series.ToList();
            if (members.Any(b => b.SeriesIndex is null))
            {
                continue;
            }

            var finished = members.Where(b => b.Status == BookReadingStatus.Finished).ToList();
            if (finished.Count == 0)
            {
                continue;
            }

            float highestFinished = finished.Max(b => b.SeriesIndex!.Value);
            var next = members
                .Where(b => b.Status != BookReadingStatus.Finished && b.Status != BookReadingStatus.Abandoned && b.SeriesIndex!.Value > highestFinished)
                .OrderBy(b => b.SeriesIndex)
                .FirstOrDefault();
            if (next is not null)
            {
                picks.Add((next, finished.Max(b => b.LastOpenedTime ?? DateTime.MinValue)));
            }
        }

        return picks.OrderByDescending(p => p.LastFinished).ThenBy(p => p.Book.Title, StringComparer.OrdinalIgnoreCase).Take(limit).Select(p => p.Book).ToList();
    }

    public static IReadOnlyList<Book> GetRecentlyAddedBooks(PaperbunkrDbContext context, DateTime nowUtc, int limit = 10, int days = 30)
    {
        DateTime since = nowUtc.AddDays(-days);
        return context.Books.AsNoTracking()
            .Where(b => b.AddedTime >= since && b.LastOpenedTime == null && b.Status == BookReadingStatus.Unread)
            .OrderByDescending(b => b.AddedTime)
            .Take(limit)
            .ToList();
    }

    public static IReadOnlyList<Collection> GetHomeCollections(PaperbunkrDbContext context, int limit = 10)
    {
        return Paperbunkr.Data.Collections.CollectionOrdering.Apply(
                context.Collections
                    .Include(c => c.Items)
                    .Where(c => c.Items.Count > 0))
            .Take(limit)
            .ToList();
    }

    public static IReadOnlyList<ResumeCandidate> GetContinueReadingMixed(PaperbunkrDbContext context, int limit = 10)
    {
        var comics = GetContinueReading(context, limit)
            .Select(c => new ResumeCandidate(c.Series, c.ResumeIssue, null, c.ResumeIssue.OpenedTime ?? DateTime.MinValue));
        var books = GetContinueReadingBooks(context, limit)
            .Select(b => new ResumeCandidate(null, null, b, b.LastOpenedTime ?? DateTime.MinValue));

        return comics.Concat(books)
            .OrderByDescending(c => c.LastTouchUtc)
            .Take(limit)
            .ToList();
    }

    public static HomeAttention? GetTopAttention(PaperbunkrDbContext context, DateTime nowUtc)
    {
        var snapshot = InsightsResolver.Build(context, nowUtc);

        if (snapshot.AlmostDone.Count > 0)
        {
            var a = snapshot.AlmostDone[0];
            return new HomeAttention(a.SeriesId, a.SeriesName, $"{a.Subtitle} in {a.SeriesName}",
                "You're close to finishing this run", a.ResumeIssueId, ResumeLabel(context, a.ResumeIssueId));
        }

        if (snapshot.Continue.FirstOrDefault(c => c.IsStalled) is { } stalled)
        {
            return new HomeAttention(stalled.SeriesId, stalled.SeriesName, $"Pick {stalled.SeriesName} back up",
                stalled.Subtitle, stalled.ResumeIssueId, ResumeLabel(context, stalled.ResumeIssueId));
        }

        if (snapshot.Gaps.Count > 0)
        {
            var g = snapshot.Gaps[0];
            string shown = string.Join(", ", g.MissingNumbers.Take(3).Select(n => $"#{n}"));
            string more = g.MissingNumbers.Count > 3 ? "…" : "";
            return new HomeAttention(g.SeriesId, g.SeriesName, $"{g.MissingNumbers.Count} missing from {g.SeriesName}",
                $"Missing {shown}{more}", null, "View series");
        }

        return null;
    }

    private static string ResumeLabel(PaperbunkrDbContext context, int? issueId)
    {
        if (issueId is not int id)
        {
            return "View series";
        }

        string? number = context.Issues.AsNoTracking().Where(i => i.Id == id).Select(i => i.Number).FirstOrDefault();
        return string.IsNullOrWhiteSpace(number) ? "Resume" : $"Resume #{number}";
    }
}
