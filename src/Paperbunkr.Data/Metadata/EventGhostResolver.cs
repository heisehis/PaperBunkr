using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum EventGhostKind
{
    Missing,

    OwnedNotMember,
}

public sealed record EventGhostMember(int IssueId, int SeriesId, string SeriesName, string Number);

public sealed record EventGhost(EventGhostKind Kind, EventArcEntry Entry, string Provider, DateTime FetchedAt, int? OwnedIssueId,
    int? AfterIssueId, int? LaneSeriesId)
{
    public string? ProviderIssueId => Provider == EventArcSnapshots.Metron ? Entry.MetronIssueId : Entry.ComicVineIssueId;

    public string? ProviderSeriesId => Provider == EventArcSnapshots.Metron ? Entry.MetronSeriesId : Entry.ComicVineSeriesId;
}

public static class EventGhostResolver
{
    public static IReadOnlyList<EventGhost> Resolve(
        IReadOnlyList<EventArcList> lists,
        IReadOnlyList<EventGhostMember> members,
        Func<ComicProvider, string, int?> ownedByExternalId,
        Func<string, string, int, bool> likelyOwned)
    {
        var ghosts = new List<EventGhost>();
        var memberIds = members.Select(m => m.IssueId).ToHashSet();
        var metron = lists.FirstOrDefault(l => l.Provider == EventArcSnapshots.Metron);
        var metronCvIds = metron?.Entries.Select(e => e.ComicVineIssueId).OfType<string>().ToHashSet() ?? new HashSet<string>();
        var seen = new HashSet<int>();

        foreach (var list in lists.OrderBy(l => l.Provider == EventArcSnapshots.Metron ? 0 : 1))
        {
            bool extrasOnly = list.Provider != EventArcSnapshots.Metron && metron is not null;
            int? anchor = null;
            foreach (var entry in list.Entries)
            {
                int? owned = Owned(entry, ownedByExternalId);
                if (owned is int id && memberIds.Contains(id))
                {
                    anchor = id;
                    continue;
                }

                var byName = owned is null ? members.FirstOrDefault(m => SameSeries(m.SeriesName, entry.Series) && IssueNumbers.Equal(m.Number, entry.Number)) : null;
                if (byName is not null)
                {
                    anchor = byName.IssueId;
                    continue;
                }

                if (extrasOnly && entry.ComicVineIssueId is { } cv && metronCvIds.Contains(cv))
                {
                    continue;
                }

                int? lane = members.FirstOrDefault(m => SameSeries(m.SeriesName, entry.Series))?.SeriesId;
                if (owned is int ownedId)
                {
                    if (seen.Add(ownedId))
                    {
                        ghosts.Add(new EventGhost(EventGhostKind.OwnedNotMember, entry, list.Provider, list.FetchedAt, ownedId, anchor, lane));
                    }

                    continue;
                }

                if (likelyOwned(entry.Series, entry.Number, entry.Year))
                {
                    continue;
                }

                ghosts.Add(new EventGhost(EventGhostKind.Missing, entry, list.Provider, list.FetchedAt, null, anchor, lane));
            }
        }

        return ghosts;
    }

    public static bool SameSeries(string a, string b) =>
        TitleNormalizer.NamesMatch(EventSpineResolver.StripYear(a), EventSpineResolver.StripYear(b), ignoreVolume: true);

    private static int? Owned(EventArcEntry entry, Func<ComicProvider, string, int?> ownedByExternalId)
    {
        if (entry.MetronIssueId is { Length: > 0 } metron && ownedByExternalId(ComicProvider.Metron, metron) is int a)
        {
            return a;
        }

        return entry.ComicVineIssueId is { Length: > 0 } cv ? ownedByExternalId(ComicProvider.ComicVine, cv) : null;
    }
}
