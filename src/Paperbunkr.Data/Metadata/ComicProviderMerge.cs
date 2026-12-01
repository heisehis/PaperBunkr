using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ComicProviderMerge
{
    private static readonly ScrapeFieldPolicy MetronWinsPolicy = new()
    {
        Enabled = new HashSet<ScrapeField>
        {
            ScrapeField.Crossovers, ScrapeField.Characters, ScrapeField.Teams,
            ScrapeField.Writer, ScrapeField.Penciller, ScrapeField.Inker, ScrapeField.Colorist,
            ScrapeField.Letterer, ScrapeField.CoverArtist, ScrapeField.Editor, ScrapeField.Translator,
            ScrapeField.AgeRating, ScrapeField.Isbn, ScrapeField.Upc, ScrapeField.Genre,
        },
        OverwriteExisting = true,
        IgnoreBlankValues = true,
    };

    private static readonly ScrapeFieldPolicy ComicVineGapFillPolicy = new()
    {
        Enabled = new HashSet<ScrapeField> { ScrapeField.Locations, ScrapeField.AgeRating, ScrapeField.Isbn, ScrapeField.Upc, ScrapeField.Genre },
        OverwriteExisting = false,
        IgnoreBlankValues = true,
    };

    public static IReadOnlyList<ScrapeField> MergeIssue(PaperbunkrDbContext context, int issueId, ComicVineIssueDetails fromMetron, ComicVineIssueDetails? fromComicVine)
    {
        var issue = context.Issues.Include(i => i.Tags).FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return Array.Empty<ScrapeField>();
        }

        var changed = IssueDetailsApplier.Apply(issue, fromMetron, MetronWinsPolicy).ToList();
        issue.MetadataSource = ComicProvider.Metron;
        context.SaveChanges();

        CharacterResolver.SyncFromIssue(context, issue.Id);
        TeamResolver.SyncFromIssue(context, issue.Id);
        CreatorResolver.SyncFromIssue(context, issue.Id);
        ComicMetadataExternalIdSync.SyncFromIssueDetails(context, issue.Id, ComicProvider.Metron, fromMetron);
        ContinuityMetronMatchResolver.SyncFromIssueDetails(context, issue.SeriesId, ComicProvider.Metron, fromMetron.Universes);

        if (fromComicVine is not null)
        {
            var gapFilled = IssueDetailsApplier.Apply(issue, fromComicVine, ComicVineGapFillPolicy);
            context.SaveChanges();
            LocationResolver.SyncFromIssue(context, issue.Id);
            ComicMetadataExternalIdSync.SyncFromIssueDetails(context, issue.Id, ComicProvider.ComicVine, fromComicVine);
            changed.AddRange(gapFilled);
        }

        return changed.Distinct().ToList();
    }
}
