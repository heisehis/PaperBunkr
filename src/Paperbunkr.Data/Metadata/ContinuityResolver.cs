using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class ContinuityResolver
{
    public static IReadOnlyList<Continuity> GetContinuities(PaperbunkrDbContext context, int seriesId)
    {
        return context.ContinuityMemberships
            .Where(m => m.SeriesId == seriesId)
            .Select(m => m.Continuity)
            .OrderBy(c => c.Name)
            .ToList();
    }

    public static IReadOnlyList<Series> GetSeriesInContinuity(PaperbunkrDbContext context, int continuityId)
    {
        return context.ContinuityMemberships
            .Where(m => m.ContinuityId == continuityId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Series.Name)
            .Select(m => m.Series)
            .ToList();
    }

    public static IReadOnlyList<ContinuityMembership> GetMemberships(PaperbunkrDbContext context, int continuityId)
    {
        return context.ContinuityMemberships
            .Include(m => m.Series)
            .Where(m => m.ContinuityId == continuityId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Series.Name)
            .ToList();
    }

    public static IReadOnlyList<Series> GetOtherSeriesSharingContinuity(PaperbunkrDbContext context, int seriesId)
    {
        var continuityIds = context.ContinuityMemberships
            .Where(m => m.SeriesId == seriesId)
            .Select(m => m.ContinuityId)
            .ToList();

        if (continuityIds.Count == 0)
        {
            return new List<Series>();
        }

        var otherSeriesIds = context.ContinuityMemberships
            .Where(m => m.SeriesId != seriesId && continuityIds.Contains(m.ContinuityId))
            .Select(m => m.SeriesId)
            .Distinct()
            .ToList();

        return context.Series
            .Where(s => otherSeriesIds.Contains(s.Id))
            .OrderBy(s => s.Name)
            .ToList();
    }

    public static IReadOnlyList<Series> GetSeriesInBothContinuities(PaperbunkrDbContext context, int continuityAId, int continuityBId)
    {
        var inA = context.ContinuityMemberships.Where(m => m.ContinuityId == continuityAId).Select(m => m.SeriesId).ToHashSet();
        var inBoth = context.ContinuityMemberships
            .Where(m => m.ContinuityId == continuityBId)
            .Select(m => m.SeriesId)
            .AsEnumerable()
            .Where(inA.Contains)
            .ToList();

        return context.Series
            .Include(s => s.Issues)
            .Where(s => inBoth.Contains(s.Id))
            .OrderBy(s => s.Name)
            .ToList();
    }

    public static IReadOnlyList<(Continuity Continuity, int SharedSeriesCount)> GetOverlappingContinuities(PaperbunkrDbContext context, int continuityId)
    {
        var mySeriesIds = context.ContinuityMemberships.Where(m => m.ContinuityId == continuityId).Select(m => m.SeriesId).ToHashSet();
        if (mySeriesIds.Count == 0)
        {
            return new List<(Continuity, int)>();
        }

        var sharedCounts = context.ContinuityMemberships
            .Where(m => m.ContinuityId != continuityId && mySeriesIds.Contains(m.SeriesId))
            .GroupBy(m => m.ContinuityId)
            .Select(g => new { ContinuityId = g.Key, Shared = g.Count() })
            .ToList();

        if (sharedCounts.Count == 0)
        {
            return new List<(Continuity, int)>();
        }

        var otherIds = sharedCounts.Select(x => x.ContinuityId).ToList();
        var continuities = context.Continuities.Where(c => otherIds.Contains(c.Id)).ToDictionary(c => c.Id);

        return sharedCounts
            .Select(x => (Continuity: continuities[x.ContinuityId], SharedSeriesCount: x.Shared))
            .OrderByDescending(t => t.SharedSeriesCount)
            .ThenBy(t => t.Continuity.Name)
            .ToList();
    }

    public static Continuity GetOrCreate(PaperbunkrDbContext context, string name)
    {
        string trimmed = name.Trim();
        var continuities = context.Continuities.ToList();
        var existing = continuities.FirstOrDefault(c => string.Equals(c.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            ?? continuities.FirstOrDefault(c => TitleNormalizer.NamesMatch(c.Name, trimmed, ignoreVolume: false));
        if (existing is not null)
        {
            return existing;
        }

        var continuity = new Continuity { Name = trimmed, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
        context.Continuities.Add(continuity);
        context.SaveChanges();
        return continuity;
    }

    public static bool AddSeriesToContinuity(PaperbunkrDbContext context, int seriesId, int continuityId)
    {
        var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
        var continuity = context.Continuities.FirstOrDefault(c => c.Id == continuityId);
        if (series is null || continuity is null)
        {
            return false;
        }

        if (context.ContinuityMemberships.Any(m => m.ContinuityId == continuityId && m.SeriesId == seriesId))
        {
            return false;
        }

        int nextOrder = context.ContinuityMemberships
            .Where(m => m.ContinuityId == continuityId)
            .Select(m => (int?)m.SortOrder)
            .Max() ?? -1;

        context.ContinuityMemberships.Add(new ContinuityMembership
        {
            ContinuityId = continuityId,
            SeriesId = seriesId,
            SortOrder = nextOrder + 1,
        });
        continuity.UpdatedAt = DateTime.UtcNow;

        CollectionCompletion.OnSeriesAdded(context, continuity, seriesId);
        context.SaveChanges();
        return true;
    }

    public static string? InferPublisher(PaperbunkrDbContext context, int continuityId)
    {
        var seriesIds = context.ContinuityMemberships
            .Where(m => m.ContinuityId == continuityId)
            .Select(m => m.SeriesId)
            .ToList();
        if (seriesIds.Count == 0)
        {
            return null;
        }

        var ranked = context.Issues
            .Where(i => seriesIds.Contains(i.SeriesId) && i.Publisher != null && i.Publisher != "")
            .Select(i => i.Publisher!)
            .AsEnumerable()
            .Select(StoryArcGroupingResolver.NormalizePublisher)
            .Where(p => p.Length > 0)
            .GroupBy(p => p, StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Publisher = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToList();

        if (ranked.Count == 0 || (ranked.Count > 1 && ranked[0].Count == ranked[1].Count))
        {
            return null;
        }

        return ranked[0].Publisher;
    }

    public static void RemoveSeriesFromContinuity(PaperbunkrDbContext context, int seriesId, int continuityId)
    {
        var membership = context.ContinuityMemberships
            .FirstOrDefault(m => m.ContinuityId == continuityId && m.SeriesId == seriesId);
        if (membership is null)
        {
            return;
        }

        context.ContinuityMemberships.Remove(membership);
        context.SaveChanges();
    }

    public static void SetMembershipNote(PaperbunkrDbContext context, int continuityId, int seriesId, string? note)
    {
        var membership = context.ContinuityMemberships
            .FirstOrDefault(m => m.ContinuityId == continuityId && m.SeriesId == seriesId);
        if (membership is null)
        {
            return;
        }

        membership.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        context.SaveChanges();
    }

    public static void SetMembershipOrder(PaperbunkrDbContext context, int continuityId, IReadOnlyList<int> orderedSeriesIds)
    {
        var memberships = context.ContinuityMemberships
            .Where(m => m.ContinuityId == continuityId)
            .ToList();
        if (memberships.Count == 0)
        {
            return;
        }

        int next = 0;
        foreach (int seriesId in orderedSeriesIds)
        {
            var match = memberships.FirstOrDefault(m => m.SeriesId == seriesId);
            if (match is not null)
            {
                match.SortOrder = next++;
            }
        }

        foreach (var leftover in memberships.Where(m => !orderedSeriesIds.Contains(m.SeriesId)).OrderBy(m => m.SortOrder))
        {
            leftover.SortOrder = next++;
        }

        context.SaveChanges();
    }

    public static int Merge(PaperbunkrDbContext context, int sourceId, int targetId)
    {
        if (sourceId == targetId)
        {
            return 0;
        }

        var source = context.Continuities.FirstOrDefault(c => c.Id == sourceId);
        var target = context.Continuities.FirstOrDefault(c => c.Id == targetId);
        if (source is null || target is null)
        {
            return 0;
        }

        var sourceMemberships = context.ContinuityMemberships.Where(m => m.ContinuityId == sourceId).ToList();
        var targetSeriesIds = context.ContinuityMemberships.Where(m => m.ContinuityId == targetId).Select(m => m.SeriesId).ToHashSet();
        int nextOrder = context.ContinuityMemberships
            .Where(m => m.ContinuityId == targetId)
            .Select(m => (int?)m.SortOrder)
            .Max() ?? -1;

        int carried = 0;
        foreach (var membership in sourceMemberships)
        {
            if (targetSeriesIds.Add(membership.SeriesId))
            {
                context.ContinuityMemberships.Add(new ContinuityMembership
                {
                    ContinuityId = targetId,
                    SeriesId = membership.SeriesId,
                    Note = membership.Note,
                    SortOrder = ++nextOrder,
                });
                carried++;
            }
        }

        context.Continuities.Remove(source);
        target.UpdatedAt = DateTime.UtcNow;
        context.SaveChanges();
        return carried;
    }
}
