using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ContentTypeEvidenceItem(
    ExternalMetadataProvider Provider,
    string? ExternalId,
    string? MatchedTitle,
    double Score,
    string? Raw,
    ContentType? Type,
    bool QueueOnly);

public static class ContentTypeEvidence
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public static string? Serialize(IReadOnlyList<ContentTypeEvidenceItem> items) =>
        items.Count == 0 ? null : JsonSerializer.Serialize(items, Options);

    public static IReadOnlyList<ContentTypeEvidenceItem> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<ContentTypeEvidenceItem>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<ContentTypeEvidenceItem>>(json, Options) ?? new List<ContentTypeEvidenceItem>();
        }
        catch (JsonException)
        {
            return Array.Empty<ContentTypeEvidenceItem>();
        }
    }
}

public enum ContentTypeOutcomeKind
{
    NoMatch,

    Queue,

    AutoApply,
}

public sealed record ContentTypeOutcome(
    ContentTypeOutcomeKind Kind,
    ContentType? Type,
    double Confidence,
    bool Conflict,
    IReadOnlyList<ContentTypeEvidenceItem> Evidence);

public static class ContentTypeDecision
{
    public static ContentTypeOutcome Decide(
        IReadOnlyList<ContentTypeEvidenceItem> evidence,
        IReadOnlyCollection<ContentType> corroboration,
        bool askBefore)
    {
        var usable = evidence
            .Where(e => e.Type is not null && e.Score >= TitleMatchScorer.ReviewThreshold)
            .ToList();

        if (usable.Count == 0)
        {
            return new ContentTypeOutcome(ContentTypeOutcomeKind.NoMatch, null, 0, false, evidence);
        }

        var voting = usable.Where(e => !e.QueueOnly && e.Score >= TitleMatchScorer.AutoThreshold).ToList();
        bool conflict = usable.Select(e => e.Type).Distinct().Count() > 1;

        ContentType chosen = (voting.Count > 0 ? voting : usable)
            .GroupBy(e => e.Type!.Value)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Max(e => e.Score))
            .First().Key;

        bool autoApply = !askBefore
            && !conflict
            && voting.Count > 0
            && (voting.Select(v => v.Provider).Distinct().Count() >= 2 || corroboration.Contains(chosen));

        double confidence = autoApply
            ? voting.Min(v => v.Score)
            : usable.Where(e => e.Type == chosen).Max(e => e.Score);

        return new ContentTypeOutcome(
            autoApply ? ContentTypeOutcomeKind.AutoApply : ContentTypeOutcomeKind.Queue,
            chosen, confidence, conflict, evidence);
    }
}
