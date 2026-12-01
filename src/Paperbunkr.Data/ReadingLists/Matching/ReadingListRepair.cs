using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ReadingLists.Matching;

public sealed record RepairRelink(int ReadingListId, string ListName, string Asked, string Found, string Why);

public sealed record RepairPreview(
    IReadOnlyList<RepairRelink> Relinks,
    int NeedChoice,
    int StillMissing,
    IReadOnlyList<string> AlreadyInList,
    IReadOnlyList<string> SplitSeries,
    int UnusedPlaceholders)
{
    public bool HasWork => Relinks.Count > 0;
}

public static class ReadingListRepair
{
    public static RepairPreview Preview(PaperbunkrDbContext context)
    {
        var library = LibraryIndex.Load(context);
        var waiting = context.ReadingListItemSources.AsNoTracking()
            .Where(s => s.Method != MatchMethod.User && s.Item!.Issue!.IsPlaceholder)
            .Select(s => new { Source = s, s.Item!.ReadingListId, s.Item.SortOrder, ListName = s.Item.ReadingList!.Name })
            .AsEnumerable()
            .OrderBy(s => s.ListName, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.ReadingListId).ThenBy(s => s.SortOrder)
            .ToList();

        var listIds = waiting.Select(w => w.ReadingListId).Distinct().ToList();
        var inList = context.ReadingListItems.AsNoTracking()
            .Where(i => listIds.Contains(i.ReadingListId))
            .Select(i => new { i.ReadingListId, i.IssueId })
            .AsEnumerable()
            .GroupBy(i => i.ReadingListId)
            .ToDictionary(g => g.Key, g => g.Select(i => i.IssueId).ToHashSet());

        var relinks = new List<RepairRelink>();
        var collisions = new List<string>();
        int needChoice = 0, missing = 0;
        foreach (var entry in waiting)
        {
            var reference = ReadingListResolver.ToReference(entry.Source);
            var match = MatchEngine.Match(reference, library);
            if (match.AutoLink is not { } comic)
            {
                _ = match.NeedsChoice ? needChoice++ : missing++;
            }
            else if (!inList[entry.ReadingListId].Add(comic.Id))
            {
                collisions.Add($"{entry.ListName}: {reference.Display}");
            }
            else
            {
                string found = comic.Year is int year ? $"{comic.SeriesName} #{comic.Number} ({year})" : $"{comic.SeriesName} #{comic.Number}";
                relinks.Add(new RepairRelink(entry.ReadingListId, entry.ListName, reference.Display, found, match.Candidates[0].Summary));
            }
        }

        var owningRows = context.Issues.AsNoTracking()
            .Where(i => !i.IsPlaceholder && i.Series!.RemoteSourceId == null)
            .Select(i => new { i.SeriesId, i.Series!.Name })
            .Distinct()
            .AsEnumerable()
            .GroupBy(s => SeriesKeys.Of(s.Name))
            .Where(g => g.Count() > 1)
            .Select(g => string.Join(" · ", g.OrderBy(s => s.SeriesId).Select(s => s.Name)))
            .OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        int unused = context.Issues.Count(i => i.IsPlaceholder && !context.ReadingListItems.Any(item => item.IssueId == i.Id));
        return new RepairPreview(relinks, needChoice, missing, collisions, owningRows, unused);
    }

    public static HealResult Apply(PaperbunkrDbContext context) => ReadingListHealer.RecheckAll(context);
}
