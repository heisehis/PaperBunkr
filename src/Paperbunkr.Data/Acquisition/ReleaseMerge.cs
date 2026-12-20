using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed record MergedRelease(PullListRelease Release, PullListRelease? Twin);

public static class ReleaseMerge
{
    public const int MaxDaysApart = 3;

    public static IReadOnlyList<MergedRelease> Collapse(IReadOnlyList<PullListRelease> releases)
    {
        var secondary = releases.Where(r => r.Provider == ComicProvider.VerseDB).ToList();
        if (secondary.Count == 0 || secondary.Count == releases.Count)
        {
            return releases.Select(r => new MergedRelease(r, null)).ToList();
        }

        var byName = secondary.GroupBy(r => SeriesNames.Key(r.SeriesName)).Where(g => g.Key.Length > 0).ToDictionary(g => g.Key, g => g.ToList());
        var used = new HashSet<PullListRelease>();
        var twins = new Dictionary<PullListRelease, PullListRelease>();
        foreach (var release in releases.Where(r => r.Provider != ComicProvider.VerseDB))
        {
            if (byName.TryGetValue(SeriesNames.Key(release.SeriesName), out var candidates)
                && candidates.Where(c => !used.Contains(c) && SameIssue(release, c))
                    .OrderBy(c => Math.Abs((c.StoreDate.Date - release.StoreDate.Date).TotalDays)).FirstOrDefault() is { } twin)
            {
                used.Add(twin);
                twins[release] = twin;
            }
        }

        return releases.Where(r => !used.Contains(r)).Select(r => new MergedRelease(r, twins.GetValueOrDefault(r))).ToList();
    }

    public static bool SameIssue(PullListRelease a, PullListRelease b) =>
        a.Provider != b.Provider
        && IssueNumbers.Equal(a.IssueNumber, b.IssueNumber)
        && Math.Abs((a.StoreDate.Date - b.StoreDate.Date).TotalDays) <= MaxDaysApart
        && SeriesNames.Same(a.SeriesName, b.SeriesName);

    public static string? Badge(MergedRelease merged, bool mixed) =>
        !mixed ? null
        : merged.Twin is { } twin ? $"{ComicProviderFactory.DisplayName(merged.Release.Provider)} + {ComicProviderFactory.DisplayName(twin.Provider)}"
        : ComicProviderFactory.DisplayName(merged.Release.Provider);
}
