using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class RequestPreviewBuilder
{
    public static RequestPreview ForReadingList(PaperbunkrDbContext context, int readingListId)
    {
        var placeholders = context.ReadingListItems.AsNoTracking()
            .Where(i => i.ReadingListId == readingListId && i.Issue != null && i.Issue.IsPlaceholder)
            .Select(i => new { Series = i.Issue!.Series != null ? i.Issue.Series.Name : string.Empty, i.Issue.Number })
            .ToList();
        var wanted = context.WantedIssues.AsNoTracking()
            .Where(w => w.Status != WantedIssueStatus.Ignored && w.WatchedSeries != null)
            .Select(w => new { w.WatchedSeries!.Name, w.IssueNumber })
            .ToList();

        var groups = placeholders
            .GroupBy(p => p.Series, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var numbers = g.Select(p => p.Number ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var already = numbers.Where(n => wanted.Any(w => SeriesNames.Same(w.Name, g.Key) && IssueNumbers.Equal(w.IssueNumber, n))).ToList();
                return new RequestPreviewGroup(string.IsNullOrWhiteSpace(g.Key) ? "Unknown series" : g.Key, numbers.Except(already).ToList(), already.Count, 0);
            })
            .ToList();
        return new RequestPreview(groups);
    }
}

public sealed record RequestPreviewGroup(string SeriesName, IReadOnlyList<string> ToAdd, int AlreadyWanted, int AlreadyOwned, string? CantMatch = null);

public sealed record RequestPreview(IReadOnlyList<RequestPreviewGroup> Groups)
{
    public const int MaxNumbersShown = 8;

    public int ToAddCount => Groups.Where(g => g.CantMatch is null).Sum(g => g.ToAdd.Count);

    public bool HasAnythingToAdd => ToAddCount > 0;

    public string ConfirmLabel => ToAddCount == 1 ? "Request 1 issue" : $"Request {ToAddCount} issues";

    public string Message
    {
        get
        {
            int series = Groups.Count(g => g.CantMatch is null && g.ToAdd.Count > 0);
            string head = ToAddCount == 0
                ? "There is nothing new to request."
                : $"{ToAddCount} issue{(ToAddCount == 1 ? string.Empty : "s")} from {series} series will be added to Wanted.";
            int unmatched = Groups.Count(g => g.CantMatch is not null);
            return unmatched == 0 ? head : $"{head} {unmatched} series can't be matched yet and {(unmatched == 1 ? "is" : "are")} skipped.";
        }
    }

    public IReadOnlyList<string> Lines() => Groups.Select(Line).ToList();

    public static string Line(RequestPreviewGroup group)
    {
        if (group.CantMatch is not null)
        {
            return $"{group.SeriesName}: {group.CantMatch}";
        }

        var parts = new List<string>();
        if (group.ToAdd.Count > 0)
        {
            string numbers = string.Join(", ", group.ToAdd.Take(MaxNumbersShown).Select(n => "#" + n));
            parts.Add(group.ToAdd.Count > MaxNumbersShown ? $"{numbers} and {group.ToAdd.Count - MaxNumbersShown} more" : numbers);
        }

        if (group.AlreadyWanted > 0)
        {
            parts.Add($"{group.AlreadyWanted} already wanted");
        }

        if (group.AlreadyOwned > 0)
        {
            parts.Add($"{group.AlreadyOwned} already yours");
        }

        return $"{group.SeriesName}: {(parts.Count == 0 ? "nothing to add" : string.Join(" · ", parts))}";
    }
}
