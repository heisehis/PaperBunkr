using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed record DigestRelease(PullListRelease Release, ReleaseSeriesInfo? Series, bool IsFollowed, bool IsRequested)
{
    public PullListRelease? Twin { get; init; }

    public string? Badge { get; init; }

    public bool IsOnPull => IsFollowed || IsRequested;
}

public sealed record WeeklyCost(decimal Total, string Currency, int Priced, int Unpriced)
{
    public bool SomeMissing => Unpriced > 0;
}

public sealed record WeeklyDigestResult(
    DateTime WeekStart,
    IReadOnlyList<DigestRelease> PullList,
    IReadOnlyList<DigestRelease> NewNumberOnes,
    IReadOnlyList<DigestRelease> OrderBy,
    IReadOnlyList<WantedIssue> Arrived,
    WeeklyCost? Cost);

public static class WeeklyDigest
{
    public const int OrderWindowDays = 7;
    public const int ArrivedDays = 14;

    public static DateTime WeekStart(DateTime date)
    {
        int offset = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-offset);
    }

    public static WeeklyDigestResult Build(PaperbunkrDbContext context, DateTime today, DateTime nowUtc)
    {
        var weekStart = WeekStart(today);
        var weekEnd = weekStart.AddDays(6);
        var orderEnd = today.Date.AddDays(OrderWindowDays);

        var releases = context.PullListReleases.AsNoTracking()
            .Where(r => !r.IsHidden && ((r.StoreDate >= weekStart && r.StoreDate <= weekEnd.AddDays(1)) || (r.FocDate != null && r.FocDate >= today.Date && r.FocDate <= orderEnd)))
            .ToList();
        var listProvider = PullListService.ListProvider(context);
        var seriesInfo = context.ReleaseSeries.AsNoTracking().ToDictionary(m => (m.Provider, m.SeriesId));
        var pullMembership = PullMembership.Load(context, listProvider);

        bool mixed = context.PullListReleases.Any(r => r.Provider == ComicProvider.VerseDB);
        var collapsed = ReleaseMerge.Collapse(releases);

        DigestRelease ToDigest(MergedRelease m) => new(m.Release, seriesInfo.GetValueOrDefault((m.Release.Provider, m.Release.SeriesId)),
            pullMembership.IsFollowed(m.Release) || (m.Twin is not null && pullMembership.IsFollowed(m.Twin)),
            pullMembership.IsRequested(m.Release) || (m.Twin is not null && pullMembership.IsRequested(m.Twin)))
        {
            Twin = m.Twin,
            Badge = ReleaseMerge.Badge(m, mixed),
        };

        var inWeek = collapsed.Where(m => m.Release.StoreDate.Date >= weekStart && m.Release.StoreDate.Date <= weekEnd)
            .OrderBy(m => m.Release.StoreDate).ThenBy(m => m.Release.SeriesName, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Release.IssueNumber)
            .Select(ToDigest).ToList();

        var pull = inWeek.Where(d => d.IsOnPull).ToList();
        var numberOnes = inWeek.Where(d => NewIssueRules.IsNewNumberOne(d.Release.IssueNumber, d.Series?.SeriesType)).ToList();
        var orderBy = collapsed.Where(m => m.Release.FocDate is DateTime foc && foc.Date >= today.Date && foc.Date <= orderEnd)
            .Select(ToDigest).Where(d => d.IsOnPull)
            .OrderBy(d => d.Release.FocDate).ThenBy(d => d.Release.SeriesName, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Release.IssueNumber)
            .ToList();

        var arrivedSince = nowUtc.AddDays(-ArrivedDays);
        var arrived = context.WantedIssues.AsNoTracking().Include(w => w.WatchedSeries).Include(w => w.Issue)
            .Where(w => w.Status == WantedIssueStatus.Imported && w.ImportedAt != null && w.ImportedAt >= arrivedSince)
            .OrderByDescending(w => w.ImportedAt)
            .AsEnumerable()
            .Where(w => w.Issue is null || w.Issue.OpenedTime is null)
            .ToList();

        return new WeeklyDigestResult(weekStart, pull, numberOnes, orderBy, arrived, CostOf(pull));
    }

    public static WeeklyCost? CostOf(IReadOnlyList<DigestRelease> pull)
    {
        var priced = pull.Where(d => d.Release.Price is not null && !string.IsNullOrWhiteSpace(d.Release.PriceCurrency)).ToList();
        if (priced.Count == 0)
        {
            return null;
        }

        string currency = priced.GroupBy(d => d.Release.PriceCurrency!, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase).First().Key;
        var same = priced.Where(d => string.Equals(d.Release.PriceCurrency, currency, StringComparison.OrdinalIgnoreCase)).ToList();
        return new WeeklyCost(same.Sum(d => d.Release.Price!.Value), currency.ToUpperInvariant(), same.Count, pull.Count - same.Count);
    }

    public static string FormatCost(WeeklyCost cost)
    {
        string amount = cost.Currency switch
        {
            "USD" => "$" + cost.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            "GBP" => "£" + cost.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            "EUR" => "€" + cost.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            _ => cost.Total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " " + cost.Currency,
        };
        return cost.SomeMissing ? amount + " (some prices missing)" : amount;
    }
}
