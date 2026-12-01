namespace Paperbunkr.Data.Metadata;

public static class ContinuityMembershipLines
{
    public static Dictionary<int, string> OtherContinuityLines(PaperbunkrDbContext context, IReadOnlyCollection<int> seriesIds, int? excludingContinuityId)
    {
        if (seriesIds.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        return context.ContinuityMemberships
            .Where(m => seriesIds.Contains(m.SeriesId) && m.ContinuityId != excludingContinuityId)
            .Select(m => new { m.SeriesId, m.Continuity.Name })
            .ToList()
            .GroupBy(m => m.SeriesId)
            .ToDictionary(
                g => g.Key,
                g => "Also in: " + string.Join(", ", g.Select(m => m.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));
    }
}
