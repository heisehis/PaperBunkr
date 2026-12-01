using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record EventSuggestion(Issue Issue, FormatSignalStrength Strength, EventMembershipRole? SuggestedRole, string Reason);

internal static class EventSuggestionResolver
{
    public static IReadOnlyList<EventSuggestion> GetSuggestions(PaperbunkrDbContext context, int storyEventId)
    {
        var storyEvent = context.StoryEvents.FirstOrDefault(e => e.Id == storyEventId);
        if (storyEvent is null)
        {
            return Array.Empty<EventSuggestion>();
        }

        var memberIssueIds = context.EventMemberships
            .Where(m => m.StoryEventId == storyEventId)
            .Select(m => m.IssueId)
            .ToHashSet();

        var dismissedIssueIds = context.EventSuggestionDismissals
            .Where(d => d.StoryEventId == storyEventId)
            .Select(d => d.IssueId)
            .ToHashSet();

        var effectiveStart = EventEnrichment.EventPublicationDate.Effective(storyEvent, false);
        var effectiveEnd = EventEnrichment.EventPublicationDate.Effective(storyEvent, true);
        bool hasRange = effectiveStart is not null || effectiveEnd is not null;
        bool nameSet = !string.IsNullOrWhiteSpace(storyEvent.Name);

        var candidates = context.Issues
            .Include(i => i.Series)
            .Where(i => i.Format != null && i.Format != "")
            .AsEnumerable()
            .Where(i => !memberIssueIds.Contains(i.Id) && !dismissedIssueIds.Contains(i.Id));

        var result = new List<EventSuggestion>();
        foreach (var issue in candidates)
        {
            var signal = FormatSignalCatalog.Resolve(issue.Format);
            if (signal.Strength == FormatSignalStrength.None)
            {
                continue;
            }

            bool yearInRange = hasRange && issue.Year is int year
                && (effectiveStart is null || year >= effectiveStart.Year)
                && (effectiveEnd is null || year <= effectiveEnd.Year);

            bool seriesGroupMatch = nameSet && (issue.SeriesGroup ?? string.Empty).Contains(storyEvent.Name, StringComparison.OrdinalIgnoreCase);
            bool storyArcMatch = nameSet && (issue.StoryArc ?? string.Empty).Contains(storyEvent.Name, StringComparison.OrdinalIgnoreCase);

            if (!yearInRange && !seriesGroupMatch && !storyArcMatch)
            {
                continue;
            }

            var reasons = new List<string> { $"Format: {issue.Format}" };
            if (yearInRange)
            {
                reasons.Add($"published {issue.Year}, within event range");
            }

            if (seriesGroupMatch)
            {
                reasons.Add("Series Group matches event name");
            }

            if (storyArcMatch)
            {
                reasons.Add("Story Arc matches event name");
            }

            result.Add(new EventSuggestion(issue, signal.Strength, signal.SuggestedRole, string.Join(" · ", reasons)));
        }

        return result
            .OrderByDescending(s => s.Strength)
            .ThenBy(s => s.Issue.Year ?? int.MaxValue)
            .ThenBy(s => s.Issue.Series?.Name)
            .ToList();
    }

    public static void Dismiss(PaperbunkrDbContext context, int storyEventId, int issueId)
    {
        bool already = context.EventSuggestionDismissals.Any(d => d.StoryEventId == storyEventId && d.IssueId == issueId);
        if (already)
        {
            return;
        }

        context.EventSuggestionDismissals.Add(new EventSuggestionDismissal { StoryEventId = storyEventId, IssueId = issueId });
        context.SaveChanges();
    }

    public static void Restore(PaperbunkrDbContext context, int storyEventId, int issueId)
    {
        var row = context.EventSuggestionDismissals.FirstOrDefault(d => d.StoryEventId == storyEventId && d.IssueId == issueId);
        if (row is not null)
        {
            context.EventSuggestionDismissals.Remove(row);
            context.SaveChanges();
        }
    }

    public static IReadOnlyList<Issue> GetDismissed(PaperbunkrDbContext context, int storyEventId) =>
        context.EventSuggestionDismissals
            .Include(d => d.Issue).ThenInclude(i => i!.Series)
            .Where(d => d.StoryEventId == storyEventId && d.Issue != null)
            .OrderByDescending(d => d.DismissedAt)
            .Select(d => d.Issue!)
            .ToList();
}
