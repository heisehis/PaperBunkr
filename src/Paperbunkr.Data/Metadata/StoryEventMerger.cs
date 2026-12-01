using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record StoryEventMergeResult(int SurvivorId, string SurvivorName, int RemovedId, string RemovedName, int IssuesAdded);

public static class StoryEventMerger
{
    public static bool FirstSurvives(StoryEvent a, int aMembers, StoryEvent b, int bMembers)
    {
        if (a.Origin != b.Origin)
        {
            return a.Origin == StoryEventOrigin.User;
        }

        if (aMembers != bMembers)
        {
            return aMembers > bMembers;
        }

        return a.Id < b.Id;
    }

    public static StoryEventMergeResult Merge(PaperbunkrDbContext context, int eventAId, int eventBId)
    {
        if (eventAId == eventBId)
        {
            throw new ArgumentException("Cannot merge an event with itself.", nameof(eventBId));
        }

        using var transaction = context.Database.BeginTransaction();

        var events = context.StoryEvents
            .Include(e => e.Members).ThenInclude(m => m.Issue).ThenInclude(i => i!.Series)
            .Include(e => e.Aliases)
            .Include(e => e.Tags).Include(e => e.TypeAssignments)
            .Where(e => e.Id == eventAId || e.Id == eventBId)
            .ToList();
        var a = events.Single(e => e.Id == eventAId);
        var b = events.Single(e => e.Id == eventBId);
        bool aSurvives = FirstSurvives(a, a.Members.Count, b, b.Members.Count);
        var survivor = aSurvives ? a : b;
        var loser = aSurvives ? b : a;
        string removedName = loser.Name;

        var memberSeries = survivor.Members.Concat(loser.Members)
            .Select(m => m.Issue?.Series?.Name)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        MergeNameAndAliases(context, survivor, loser, memberSeries);
        MergeMetadata(context, survivor, loser);
        int issuesAdded = MergeMembers(context, survivor, loser);
        RepointReferences(context, survivor.Id, loser.Id);

        survivor.IdentityMemberKey = null;
        survivor.UpdatedAt = DateTime.UtcNow;

        context.SaveChanges();
        context.StoryEvents.Remove(loser);
        context.SaveChanges();
        transaction.Commit();

        return new StoryEventMergeResult(survivor.Id, survivor.Name, loser.Id, removedName, issuesAdded);
    }

    private static void MergeNameAndAliases(PaperbunkrDbContext context, StoryEvent survivor, StoryEvent loser, IReadOnlyList<string> memberSeries)
    {
        string oldSurvivorName = survivor.Name;
        if (survivor.Origin != StoryEventOrigin.User && loser.Origin != StoryEventOrigin.User)
        {
            if (EventNameKeys.WithoutSeriesPrefix(survivor.Name, memberSeries) is { } stripped
                && EventNameKeys.Key(stripped) == EventNameKeys.Key(loser.Name))
            {
                survivor.Name = loser.Name;
            }
        }
        else if (survivor.Origin != StoryEventOrigin.User && loser.Origin == StoryEventOrigin.User)
        {
            survivor.Name = loser.Name;
        }

        if (loser.Origin == StoryEventOrigin.User || survivor.Origin == StoryEventOrigin.User)
        {
            survivor.Origin = StoryEventOrigin.User;
        }

        string finalKey = EventNameKeys.Key(survivor.Name);
        var existingKeys = survivor.Aliases.Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        existingKeys.Add(finalKey);

        var incoming = new List<(string Name, string Key)>();
        if (!string.Equals(oldSurvivorName, survivor.Name, StringComparison.Ordinal))
        {
            incoming.Add((oldSurvivorName, EventNameKeys.Key(oldSurvivorName)));
        }

        incoming.Add((loser.Name, EventNameKeys.Key(loser.Name)));
        incoming.AddRange(loser.Aliases.Select(x => (x.Name, x.Key)));

        foreach (var (name, key) in incoming)
        {
            if (key.Length > 0 && existingKeys.Add(key))
            {
                survivor.Aliases.Add(new StoryEventAlias { Name = name, Key = key, Source = StoryEventAliasSource.Merge });
            }
        }
    }

    private static void MergeMetadata(PaperbunkrDbContext context, StoryEvent survivor, StoryEvent loser)
    {
        survivor.ComicVineArcId ??= loser.ComicVineArcId;
        survivor.MetronArcId ??= loser.MetronArcId;
        survivor.GcdArcId ??= loser.GcdArcId;
        survivor.SpineSeriesId ??= loser.SpineSeriesId;
        foreach (var change in context.EventMetadataChanges.Where(c => c.StoryEventId == survivor.Id || c.StoryEventId == loser.Id).ToList())
        {
            int originalId = change.StoryEventId;
            change.MergeInvalidated = true; change.StoryEventId = survivor.Id; change.StoryEvent = survivor;
            change.EvidenceJson = System.Text.Json.JsonSerializer.Serialize(new { OriginalEventId = originalId, Evidence = change.EvidenceJson });
        }
        foreach (var field in Enum.GetValues<EventMetadataField>())
        {
            var value = EventEnrichment.EventMetadataStore.Value(context, loser, field);
            if (value is null) continue;
            if (EventEnrichment.EventMetadataStore.Eligible(context, survivor, field))
                EventEnrichment.EventMetadataStore.Set(context, survivor, field, value);
            context.EventMetadataChanges.Add(new()
            {
                StoryEvent = survivor, OperationId = Guid.NewGuid(), Field = field, AfterValue = value, MergeInvalidated = true,
                EvidenceJson = System.Text.Json.JsonSerializer.Serialize(new { OriginalEventId = loser.Id, Reason = "Alternative retained from merged event" }),
            });
        }
    }

    private static int MergeMembers(PaperbunkrDbContext context, StoryEvent survivor, StoryEvent loser)
    {
        var order = survivor.Members.OrderBy(m => m.Position).ThenBy(m => m.Id).ToList();
        var byIssue = order.GroupBy(m => m.IssueId).ToDictionary(g => g.Key, g => g.First());
        int added = 0;
        var undated = new List<EventMembership>();

        foreach (var incoming in loser.Members.OrderBy(m => m.Position).ThenBy(m => m.Id).ToList())
        {
            if (byIssue.TryGetValue(incoming.IssueId, out var existing))
            {
                if (RoleStrength(incoming) > RoleStrength(existing))
                {
                    CopyRole(incoming, existing);
                }

                context.EventMemberships.Remove(incoming);
                continue;
            }

            incoming.StoryEventId = survivor.Id;
            byIssue[incoming.IssueId] = incoming;
            added++;

            if (CoverDate(incoming) is not int date)
            {
                undated.Add(incoming);
                continue;
            }

            order.Insert(InsertIndex(order, date), incoming);
        }

        order.AddRange(undated);
        for (int i = 0; i < order.Count; i++)
        {
            order[i].Position = i + 1;
        }

        return added;
    }

    private static int InsertIndex(List<EventMembership> order, int date)
    {
        int lastOnOrBefore = -1;
        int firstAfter = -1;
        for (int i = 0; i < order.Count; i++)
        {
            if (CoverDate(order[i]) is not int d)
            {
                continue;
            }

            if (d <= date)
            {
                lastOnOrBefore = i;
            }
            else if (firstAfter < 0)
            {
                firstAfter = i;
            }
        }

        if (lastOnOrBefore >= 0)
        {
            return lastOnOrBefore + 1;
        }

        return firstAfter >= 0 ? firstAfter : order.Count;
    }

    private static int? CoverDate(EventMembership m) =>
        m.Issue?.Year is int year ? (year * 100) + (m.Issue.Month is >= 1 and <= 12 ? m.Issue.Month.Value : 0) : null;

    internal static int RoleStrength(EventMembership m) =>
        (m.Role != EventMembershipRole.Core ? 2 : 0) + (m.RoleSource != RoleAssignmentSource.Auto ? 1 : 0);

    private static void CopyRole(EventMembership from, EventMembership to)
    {
        to.Role = from.Role;
        to.RoleSource = from.RoleSource;
        to.RoleReason = from.RoleReason;
        to.SuggestedRole = from.SuggestedRole;
        to.SuggestedReason = from.SuggestedReason;
        to.RoleSuggestionDismissed = from.RoleSuggestionDismissed;
    }

    private static void RepointReferences(PaperbunkrDbContext context, int survivorId, int loserId)
    {
        var relations = context.EventRelations
            .Where(r => r.SourceEventId == loserId || r.TargetEventId == loserId
                     || r.SourceEventId == survivorId || r.TargetEventId == survivorId)
            .ToList();
        foreach (var r in relations)
        {
            if (r.SourceEventId == loserId) r.SourceEventId = survivorId;
            if (r.TargetEventId == loserId) r.TargetEventId = survivorId;
        }

        var kept = new HashSet<(int, int, RelationType)>();
        foreach (var r in relations.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id))
        {
            var pair = r.SourceEventId < r.TargetEventId ? (r.SourceEventId, r.TargetEventId) : (r.TargetEventId, r.SourceEventId);
            if (r.SourceEventId == r.TargetEventId || !kept.Add((pair.Item1, pair.Item2, r.RelationType)))
            {
                context.EventRelations.Remove(r);
            }
        }

        var survivorDismissed = context.EventSuggestionDismissals.Where(d => d.StoryEventId == survivorId).Select(d => d.IssueId).ToHashSet();
        foreach (var d in context.EventSuggestionDismissals.Where(d => d.StoryEventId == loserId).ToList())
        {
            if (survivorDismissed.Add(d.IssueId))
            {
                d.StoryEventId = survivorId;
            }
            else
            {
                context.EventSuggestionDismissals.Remove(d);
            }
        }

        EventArcSnapshots.Merge(context, survivorId, loserId);

        foreach (var list in context.ReadingLists.Where(l => l.StoryEventId == loserId).ToList())
        {
            list.StoryEventId = survivorId;
        }

        context.StoryEventDuplicateDismissals.RemoveRange(
            context.StoryEventDuplicateDismissals.Where(d => d.LowerEventId == loserId || d.HigherEventId == loserId));
    }
}
