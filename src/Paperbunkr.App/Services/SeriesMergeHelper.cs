using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

internal static class SeriesMergeHelper
{
    internal static bool TryGetDuplicateKey(Issue issue, out (string? Number, string? Volume) key)
    {
        string? number = issue.EffectiveNumber();
        if (string.IsNullOrWhiteSpace(number))
        {
            key = default;
            return false;
        }

        key = (number, issue.EffectiveVolume());
        return true;
    }

    public static void MergeInto(PaperbunkrDbContext context, Series source, Series target)
    {
        var existingKeys = new HashSet<(string? Number, string? Volume)>();
        foreach (var issue in target.Issues)
        {
            if (TryGetDuplicateKey(issue, out var key))
            {
                existingKeys.Add(key);
            }
        }

        foreach (var issue in source.Issues.ToList())
        {
            if (!TryGetDuplicateKey(issue, out var key) || existingKeys.Add(key))
            {
                issue.SeriesId = target.Id;
                issue.Series = target;
            }
            else if (HasRestrictiveReference(context, issue.Id))
            {
                issue.SeriesId = target.Id;
                issue.Series = target;
            }
            else
            {
                context.Issues.Remove(issue);
                CoverImageCache.Invalidate(issue.Id);
            }
        }

        if (source.CoverIssueId is int sourceCoverIssueId)
        {
            target.CoverIssueId ??= sourceCoverIssueId;
            source.CoverIssueId = null;
            source.CoverIssue = null;
        }

        CarrySeriesIdentity(context, source, target);
        context.Series.Remove(source);
    }

    private static void CarrySeriesIdentity(PaperbunkrDbContext context, Series source, Series target)
    {
        var sourceLinks = context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == source.Id)
            .ToList();
        var targetProviders = context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == target.Id)
            .Select(e => e.Provider)
            .ToHashSet();
        foreach (var link in sourceLinks)
        {
            if (targetProviders.Add(link.Provider))
            {
                link.EntityId = target.Id;
            }
            else
            {
                context.ComicMetadataExternalIds.Remove(link);
            }
        }

        foreach (var title in context.SeriesTitles.Where(t => t.SeriesId == source.Id).ToList())
        {
            if (!context.SeriesTitles.Any(t => t.SeriesId == target.Id && t.Type == title.Type && t.Value == title.Value))
            {
                title.SeriesId = target.Id;
                title.Series = target;
            }
        }

        foreach (var tag in context.Set<SeriesTag>().Where(t => t.SeriesId == source.Id).ToList())
        {
            if (!context.Set<SeriesTag>().Any(t => t.SeriesId == target.Id && t.Field == tag.Field && t.Value == tag.Value))
            {
                tag.SeriesId = target.Id;
                tag.Series = target;
            }
        }

        Paperbunkr.Data.ComicVine.Scraping.SeriesSplit.SetKeepTogether(target, keep: true);
    }

    private static bool HasRestrictiveReference(PaperbunkrDbContext context, int issueId) =>
        context.ReadingListItems.Any(item => item.IssueId == issueId)
        || context.EventMemberships.Any(member => member.IssueId == issueId)
        || context.Series.Any(series => series.CoverIssueId == issueId);
}
