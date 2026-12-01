using System.Linq;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssueVariantCoverSync
{
    public static void SyncFromIssueDetails(PaperbunkrDbContext context, int issueId, IReadOnlyList<ComicVineVariantCover> variants)
    {
        var existing = context.IssueVariantCovers.Where(v => v.IssueId == issueId).ToList();
        var wantedUrls = variants.Select(v => v.ImageUrl).ToHashSet();

        foreach (var stale in existing.Where(v => !wantedUrls.Contains(v.ImageUrl)))
        {
            context.IssueVariantCovers.Remove(stale);
        }

        foreach (var variant in variants)
        {
            var row = existing.FirstOrDefault(v => v.ImageUrl == variant.ImageUrl);
            if (row is null)
            {
                context.IssueVariantCovers.Add(new IssueVariantCover { IssueId = issueId, Name = variant.Name, ImageUrl = variant.ImageUrl });
            }
            else if (row.Name != variant.Name)
            {
                row.Name = variant.Name;
            }
        }

        context.SaveChanges();
    }
}
