using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public static class CollectionBadgeStore
{
    private static readonly IReadOnlyList<CollectionBadge> None = Array.Empty<CollectionBadge>();
    private static IReadOnlyDictionary<int, IReadOnlyList<CollectionBadge>> _bySeries = new Dictionary<int, IReadOnlyList<CollectionBadge>>();
    private static IReadOnlyDictionary<int, IReadOnlyList<CollectionBadge>> _byIssue = new Dictionary<int, IReadOnlyList<CollectionBadge>>();

    public static bool Suppressed { get; set; }

    public static void Clear()
    {
        _bySeries = new Dictionary<int, IReadOnlyList<CollectionBadge>>();
        _byIssue = new Dictionary<int, IReadOnlyList<CollectionBadge>>();
    }

    public static void Set(CollectionMemberships memberships, IEnumerable<Collection> collections)
    {
        var byId = collections.ToDictionary(
            c => c.Id,
            c => new CollectionBadge(Color.TryParse(c.AccentColor ?? string.Empty, out var accent) ? accent : null, c.Name));

        IReadOnlyList<CollectionBadge> Resolve(IReadOnlyList<int> ids) =>
            ids.Where(byId.ContainsKey).Select(id => byId[id]).ToList();

        _bySeries = memberships.BySeries.ToDictionary(p => p.Key, p => Resolve(p.Value));
        _byIssue = memberships.ByIssue.ToDictionary(p => p.Key, p => Resolve(p.Value));
    }

    public static IReadOnlyList<CollectionBadge> ForSeries(int seriesId) =>
        !Suppressed && _bySeries.TryGetValue(seriesId, out var badges) ? badges : None;

    public static IReadOnlyList<CollectionBadge> ForIssue(int issueId, int seriesId)
    {
        if (Suppressed)
        {
            return None;
        }

        bool own = _byIssue.TryGetValue(issueId, out var issueBadges);
        bool viaSeries = _bySeries.TryGetValue(seriesId, out var seriesBadges);
        if (!own && !viaSeries)
        {
            return None;
        }

        if (!own)
        {
            return seriesBadges!;
        }

        if (!viaSeries)
        {
            return issueBadges!;
        }

        return issueBadges!.Concat(seriesBadges!.Where(b => !issueBadges!.Contains(b))).ToList();
    }
}
