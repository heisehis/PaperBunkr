using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record StoryEventCandidateMember(Issue Issue, int? Position);

public sealed record StoryEventCandidate(
    string ArcName,
    string Publisher,
    IReadOnlyList<StoryEventCandidateMember> Members,
    FormatSignalStrength Strength,
    string Reason,
    string? ComicVineArcId = null,
    string? MetronArcId = null);

internal static class StoryArcGroupingResolver
{
    private static readonly IReadOnlyDictionary<string, string> PublisherAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Marvel Comics"] = "Marvel",
        ["Marvel Worldwide"] = "Marvel",
        ["Marvel Worldwide, Inc."] = "Marvel",
        ["DC Comics"] = "DC",
    };

    public static string NormalizePublisher(string? publisher)
    {
        string trimmed = (publisher ?? string.Empty).Trim();
        return trimmed.Length == 0 ? string.Empty : PublisherAliases.GetValueOrDefault(trimmed, trimmed);
    }

    private static IReadOnlyList<(string ArcName, int? Position)> SplitArcs(string? storyArc, string? storyArcNumber)
    {
        var names = (storyArc ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var numbers = (storyArcNumber ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var result = new List<(string, int?)>(names.Length);
        for (int i = 0; i < names.Length; i++)
        {
            int? position = i < numbers.Length && int.TryParse(numbers[i], out int parsed) ? parsed : null;
            result.Add((names[i], position));
        }

        return result;
    }

    public static IReadOnlyList<StoryEventCandidate> GetCandidates(PaperbunkrDbContext context)
    {
        var dismissed = context.StoryEventCandidateDismissals
            .Select(d => new { d.ArcName, d.Publisher })
            .AsEnumerable()
            .Select(d => (ArcKey: TitleNormalizer.StripDown(d.ArcName).ToLowerInvariant(), Publisher: d.Publisher.ToLowerInvariant()))
            .ToHashSet();

        var existingMemberIssueIdsByArcKey = context.StoryEvents
            .Select(e => new
            {
                e.Name,
                AliasKeys = e.Aliases.Select(a => a.Key).ToList(),
                Members = e.Members.Select(m => new { m.IssueId, SeriesName = m.Issue!.Series!.Name }).ToList(),
            })
            .AsEnumerable()
            .SelectMany(e => EventNameKeys
                .For(e.Name, e.Members.Select(m => m.SeriesName).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList(), e.AliasKeys)
                .Select(key => (Key: key, IssueIds: e.Members.Select(m => m.IssueId))))
            .GroupBy(x => x.Key)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.SelectMany(x => x.IssueIds).ToHashSet());

        var groups = new Dictionary<(string ArcKey, string PublisherKey), (string Publisher, List<(string RawArcName, StoryEventCandidateMember Member)> Entries)>();

        var issuesWithArc = context.Issues.Where(i => i.StoryArc != null && i.StoryArc != string.Empty).AsEnumerable();
        foreach (var issue in issuesWithArc)
        {
            string publisher = NormalizePublisher(issue.Publisher);
            foreach (var (arcName, position) in SplitArcs(issue.StoryArc, issue.StoryArcNumber))
            {
                string arcKey = TitleNormalizer.StripDown(arcName).ToLowerInvariant();
                string publisherKey = publisher.ToLowerInvariant();

                if (dismissed.Contains((arcKey, publisherKey)))
                {
                    continue;
                }

                if (existingMemberIssueIdsByArcKey.TryGetValue(arcKey, out var memberIds) && memberIds.Contains(issue.Id))
                {
                    continue;
                }

                var key = (arcKey, publisherKey);
                if (!groups.TryGetValue(key, out var group))
                {
                    group = (publisher, new List<(string, StoryEventCandidateMember)>());
                    groups[key] = group;
                }

                group.Entries.Add((arcName, new StoryEventCandidateMember(issue, position)));
            }
        }

        return groups.Values
            .Where(g => g.Entries.Count >= 2)
            .Select(g =>
            {
                string displayArcName = g.Entries
                    .GroupBy(e => e.RawArcName, StringComparer.OrdinalIgnoreCase)
                    .Select(spelling => (spelling.Key, Count: spelling.Count(), EarliestYear: spelling.Min(e => e.Member.Issue.Year ?? int.MaxValue)))
                    .OrderByDescending(s => s.Count)
                    .ThenBy(s => s.EarliestYear)
                    .First().Key;

                var members = g.Entries.Select(e => e.Member)
                    .OrderBy(m => m.Position ?? int.MaxValue)
                    .ThenBy(m => m.Issue.Year ?? int.MaxValue)
                    .ToList();

                return new StoryEventCandidate(
                    displayArcName,
                    g.Publisher,
                    members,
                    FormatSignalStrength.Weak,
                    $"{members.Count} issues tagged with Story Arc \"{displayArcName}\"");
            })
            .OrderByDescending(c => c.Members.Count)
            .ThenBy(c => c.ArcName)
            .ToList();
    }

    public static void Dismiss(PaperbunkrDbContext context, string arcName, string publisher)
    {
        bool already = context.StoryEventCandidateDismissals.Any(d => d.ArcName == arcName && d.Publisher == publisher);
        if (already)
        {
            return;
        }

        context.StoryEventCandidateDismissals.Add(new StoryEventCandidateDismissal { ArcName = arcName, Publisher = publisher });
        context.SaveChanges();
    }

    public static void Restore(PaperbunkrDbContext context, string arcName, string publisher)
    {
        var row = context.StoryEventCandidateDismissals.FirstOrDefault(d => d.ArcName == arcName && d.Publisher == publisher);
        if (row is not null)
        {
            context.StoryEventCandidateDismissals.Remove(row);
            context.SaveChanges();
        }
    }

    public static IReadOnlyList<StoryEventCandidateDismissal> GetDismissed(PaperbunkrDbContext context) =>
        context.StoryEventCandidateDismissals.OrderByDescending(d => d.DismissedAt).ToList();
}
