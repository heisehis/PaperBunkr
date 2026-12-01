using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public sealed record CollectionHero(int CollectionId, int? ContinueIssueId, string? ContinueLabel);

public static class CollectionContinueResolver
{
    public static CollectionHero? GetHero(PaperbunkrDbContext context, IReadOnlyList<int> collectionIds)
    {
        if (collectionIds.Count == 0)
        {
            return null;
        }

        var items = context.CollectionItems
            .AsNoTracking()
            .Where(ci => collectionIds.Contains(ci.CollectionId))
            .Include(ci => ci.Series).ThenInclude(s => s!.Issues)
            .Include(ci => ci.Issue).ThenInclude(i => i!.Series)
            .OrderBy(ci => ci.SortOrder).ThenBy(ci => ci.Id)
            .ToList();

        int? bestCollection = null;
        DateTime best = DateTime.MinValue;
        foreach (int collectionId in collectionIds)
        {
            DateTime newest = DateTime.MinValue;
            foreach (var item in items.Where(i => i.CollectionId == collectionId))
            {
                if (item.Series is { } series)
                {
                    foreach (var issue in series.Issues)
                    {
                        if (issue.OpenedTime is DateTime opened && opened > newest)
                        {
                            newest = opened;
                        }
                    }
                }
                else if (item.Issue?.OpenedTime is DateTime openedIssue && openedIssue > newest)
                {
                    newest = openedIssue;
                }
            }

            if (newest > best)
            {
                best = newest;
                bestCollection = collectionId;
            }
        }

        if (bestCollection is not int chosen)
        {
            return null;
        }

        foreach (var item in items.Where(i => i.CollectionId == chosen))
        {
            Issue? next = null;
            if (item.Series is { } series)
            {
                next = series.Issues.OrderByNumber().FirstOrDefault(IsUnread);
            }
            else if (item.Issue is { } issue && IsUnread(issue))
            {
                next = issue;
            }

            if (next is not null)
            {
                string seriesName = next.Series?.Name ?? item.Series?.Name ?? "Issue";
                string number = string.IsNullOrWhiteSpace(next.EffectiveNumber()) ? string.Empty : $" #{next.EffectiveNumber()}";
                return new CollectionHero(chosen, next.Id, $"{seriesName}{number}");
            }
        }

        return new CollectionHero(chosen, null, null);
    }

    private static bool IsUnread(Issue issue) => issue.LastPageRead is null or 0;
}
