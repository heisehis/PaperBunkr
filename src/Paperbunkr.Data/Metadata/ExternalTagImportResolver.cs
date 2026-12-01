using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ExternalTagImportResolver
{
    public static void ApplyToSeries(PaperbunkrDbContext context, Series series, ExternalMediaMetadata metadata)
    {
        bool hasGenreTags = metadata.GenreTags is { Count: > 0 };
        bool hasOtherTags = metadata.OtherTags is { Count: > 0 };
        if (!hasGenreTags && !hasOtherTags)
        {
            return;
        }

        var issues = context.Issues
            .Where(i => i.SeriesId == series.Id)
            .Include(i => i.Tags)
            .ToList();

        foreach (var issue in issues)
        {
            if (hasGenreTags)
            {
                issue.MergeFromCategorized(IssueTagField.Genre, metadata.GenreTags!.Select(v => (v, "Genre")));
            }

            if (hasOtherTags)
            {
                issue.MergeFromCategorized(IssueTagField.Tags, metadata.OtherTags!);
            }

            FillUnsetWeights(issue, metadata);
        }
    }

    private static void FillUnsetWeights(Issue issue, ExternalMediaMetadata metadata)
    {
        if (metadata.WeightedTags is not { Count: > 0 } weighted)
        {
            return;
        }

        foreach (var tag in issue.Tags.Where(t => t.Weight == IssueTagWeight.Unset))
        {
            var match = weighted.FirstOrDefault(w => w.Weight != IssueTagWeight.Unset && string.Equals(w.Name, tag.Value, System.StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                tag.Weight = match.Weight;
            }
        }
    }
}
