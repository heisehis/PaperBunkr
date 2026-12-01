using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record InferredAgeRow(Issue Issue, ComicAge Age, decimal Confidence, string? Reason);

public static class BookAgeReviewResolver
{
    public static IReadOnlyList<InferredAgeRow> GetInferred(PaperbunkrDbContext context, IReadOnlyCollection<int> seriesIds)
    {
        var issues = context.Issues
            .Include(i => i.Series)
            .Where(i => seriesIds.Contains(i.SeriesId))
            .ToList();

        var rows = new List<InferredAgeRow>();
        foreach (var issue in issues)
        {
            var (age, confidence, reason) = BookAgeResolver.Resolve(issue);
            if (age is not ComicAge resolved)
            {
                continue;
            }

            bool hasExplicitLabel = !string.IsNullOrWhiteSpace(issue.BookAge)
                && Enum.GetValues<ComicAge>().Any(a =>
                {
                    int paren = issue.BookAge!.IndexOf('(');
                    string label = (paren >= 0 ? issue.BookAge[..paren] : issue.BookAge).Trim();
                    return string.Equals(label, a.ToString(), StringComparison.OrdinalIgnoreCase);
                });

            if (hasExplicitLabel)
            {
                continue;
            }

            rows.Add(new InferredAgeRow(issue, resolved, confidence, reason));
        }

        return rows
            .OrderBy(r => r.Issue.Year ?? int.MaxValue)
            .ThenBy(r => r.Issue.Series?.Name)
            .ToList();
    }

    public static void Accept(PaperbunkrDbContext context, int issueId, ComicAge age)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        issue.BookAge = ComicAgeCatalog.All[age].CeListLabel;
        context.SaveChanges();
    }
}
