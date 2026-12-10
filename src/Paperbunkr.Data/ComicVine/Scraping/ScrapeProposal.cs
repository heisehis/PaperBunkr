using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed record ScrapeFieldChange(string Field, string Before, string After, bool IsSeriesField);

public sealed record ScrapeProposal(
    int IssueId,
    string BookLabel,
    ComicProvider Provider,
    ComicVineVolumeSearchResult Volume,
    ComicVineIssueDetails? Details,
    IReadOnlyList<ScrapeFieldChange> Changes)
{
    public static IReadOnlyList<ScrapeFieldChange> Collect(PaperbunkrDbContext context)
    {
        var changes = new List<ScrapeFieldChange>();
        context.ChangeTracker.DetectChanges();
        foreach (EntityEntry entry in context.ChangeTracker.Entries().Where(e => e.State == EntityState.Modified && e.Entity is Issue or Series))
        {
            bool series = entry.Entity is Series;
            foreach (var property in entry.Properties.Where(p => p.IsModified && p.Metadata.Name != nameof(Issue.SeriesId)))
            {
                string before = Show(property.OriginalValue);
                string after = Show(property.CurrentValue);
                if (before != after)
                {
                    changes.Add(new ScrapeFieldChange(Label(property.Metadata.Name, series), before, after, series));
                }
            }
        }

        return changes.OrderBy(c => c.IsSeriesField).ThenBy(c => c.Field, StringComparer.Ordinal).ToList();
    }

    public const string MovedToSeriesField = "Moved to series";

    public static void Revert(PaperbunkrDbContext context, IReadOnlySet<string> excludedFields)
    {
        if (excludedFields.Count == 0)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();
        foreach (EntityEntry entry in context.ChangeTracker.Entries().Where(e => e.State == EntityState.Modified && e.Entity is Issue or Series).ToList())
        {
            bool series = entry.Entity is Series;
            foreach (var property in entry.Properties.Where(p => p.IsModified && p.Metadata.Name != nameof(Issue.SeriesId)).ToList())
            {
                if (excludedFields.Contains(Label(property.Metadata.Name, series)))
                {
                    property.CurrentValue = property.OriginalValue;
                    property.IsModified = false;
                }
            }
        }
    }

    private static string Label(string property, bool series) => (series ? "Series " : string.Empty) + property switch
    {
        nameof(Issue.MetadataSource) => "Source",
        nameof(Issue.CoverArtist) => "Cover artist",
        nameof(Issue.StoryArc) => "Story arc",
        nameof(Issue.StoryArcNumber) => "Story arc number",
        nameof(Issue.SeriesGroup) => "Series group",
        nameof(Issue.AlternateNumber) => "Alternate number",
        nameof(Issue.AlternateCount) => "Alternate count",
        nameof(Issue.MainCharacterOrTeam) => "Main character or team",
        nameof(Issue.CommunityRating) => "Community rating",
        nameof(Issue.CommunityRatingCount) => "Rating count",
        nameof(Issue.ReleasedTime) => "Released",
        nameof(Issue.AgeRating) => "Age rating",
        nameof(Issue.GcdIssueId) => "GCD id",
        _ => property,
    };

    private static string Show(object? value) => value switch
    {
        null => "—",
        string s when string.IsNullOrWhiteSpace(s) => "—",
        string s => s.Length > 160 ? s[..157] + "…" : s,
        DateTime d => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, System.Globalization.CultureInfo.CurrentCulture),
        _ => value.ToString() ?? "—",
    };
}
