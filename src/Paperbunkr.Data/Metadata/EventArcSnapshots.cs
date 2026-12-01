using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.Metadata;

public sealed record EventArcEntry(string Series, string Number, int Year, string? CoverDate, string? StoreDate, string? CoverImageUrl,
    string? Title, string? ComicVineIssueId, string? ComicVineSeriesId, string? MetronIssueId, string? MetronSeriesId);

public sealed record EventArcList(int StoryEventId, string Provider, string ArcId, DateTime FetchedAt, bool IsComplete, IReadOnlyList<EventArcEntry> Entries);

public static class EventArcSnapshots
{
    public const string Metron = "Metron";
    public const string ComicVine = "ComicVine";

    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    public static EventArcSnapshot Save(PaperbunkrDbContext context, int storyEventId, string provider, string arcId, ArcEntryList list, DateTime? now = null)
    {
        var entries = list.Issues.Select(i => new EventArcEntry(i.Series, i.Number, i.Year, i.CoverDate, i.StoreDate, i.CoverImageUrl, i.Title,
            i.ComicVineIssueId, i.ComicVineSeriesId, i.MetronIssueId, i.MetronSeriesId)).ToList();
        var row = context.EventArcSnapshots.FirstOrDefault(s => s.StoryEventId == storyEventId && s.Provider == provider);
        if (row is null)
        {
            row = new EventArcSnapshot { StoryEventId = storyEventId, Provider = provider };
            context.EventArcSnapshots.Add(row);
        }

        row.ArcId = arcId;
        row.FetchedAt = now ?? DateTime.UtcNow;
        row.ReportedCount = list.ReportedCount;
        row.IsComplete = list.SkippedLines.Count == 0 && (list.ReportedCount is null || list.ReportedCount == list.Issues.Count);
        row.IssuesJson = JsonSerializer.Serialize(entries, Json);
        context.SaveChanges();
        return row;
    }

    public static IReadOnlyList<EventArcList> Load(PaperbunkrDbContext context, IReadOnlyCollection<int> storyEventIds)
    {
        if (storyEventIds.Count == 0)
        {
            return Array.Empty<EventArcList>();
        }

        return context.EventArcSnapshots.AsNoTracking()
            .Where(s => storyEventIds.Contains(s.StoryEventId))
            .ToList()
            .OrderBy(s => s.StoryEventId).ThenBy(s => s.Provider == Metron ? 0 : 1)
            .Select(s => new EventArcList(s.StoryEventId, s.Provider, s.ArcId, s.FetchedAt, s.IsComplete, Parse(s.IssuesJson)))
            .ToList();
    }

    public static void Merge(PaperbunkrDbContext context, int survivorId, int loserId)
    {
        var lists = context.EventArcSnapshots.Where(s => s.StoryEventId == survivorId || s.StoryEventId == loserId).ToList();
        foreach (var provider in lists.GroupBy(s => s.Provider))
        {
            var newest = provider.OrderByDescending(s => s.FetchedAt).ThenBy(s => s.StoryEventId == survivorId ? 0 : 1).First();
            foreach (var other in provider.Where(s => !ReferenceEquals(s, newest)))
            {
                context.EventArcSnapshots.Remove(other);
            }

            newest.StoryEventId = survivorId;
        }
    }

    private static IReadOnlyList<EventArcEntry> Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<EventArcEntry>>(json, Json) ?? new List<EventArcEntry>();
        }
        catch (JsonException)
        {
            return Array.Empty<EventArcEntry>();
        }
    }
}
