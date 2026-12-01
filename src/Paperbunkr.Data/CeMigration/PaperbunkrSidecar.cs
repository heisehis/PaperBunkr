using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.CeMigration;

public sealed record PaperbunkrSidecar
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public int Schema { get; init; } = 1;

    public float? Rating { get; init; }

    public bool? IsFinalIssue { get; init; }

    public string? StoryArcNumber { get; init; }

    public string? BookAge { get; init; }
    public string? BookCollectionStatus { get; init; }
    public string? BookCondition { get; init; }
    public string? BookLocation { get; init; }
    public string? BookNotes { get; init; }
    public string? BookOwner { get; init; }
    public float? BookPrice { get; init; }
    public string? BookStore { get; init; }

    public List<SidecarTag> Tags { get; init; } = new();

    public sealed record SidecarTag(string Field, string Value, string? Category, string Weight);

    public static PaperbunkrSidecar FromIssue(Issue issue) => new()
    {
        Rating = issue.Rating,
        IsFinalIssue = issue.IsFinalIssue,
        StoryArcNumber = NullIfEmpty(issue.StoryArcNumber),
        BookAge = NullIfEmpty(issue.BookAge),
        BookCollectionStatus = NullIfEmpty(issue.BookCollectionStatus),
        BookCondition = NullIfEmpty(issue.BookCondition),
        BookLocation = NullIfEmpty(issue.BookLocation),
        BookNotes = NullIfEmpty(issue.BookNotes),
        BookOwner = NullIfEmpty(issue.BookOwner),
        BookPrice = issue.BookPrice,
        BookStore = NullIfEmpty(issue.BookStore),
        Tags = issue.Tags
            .OrderBy(t => t.Field)
            .ThenBy(t => t.Value, System.StringComparer.OrdinalIgnoreCase)
            .Select(t => new SidecarTag(t.Field.ToString(), t.Value, NullIfEmpty(t.Category), t.Weight.ToString()))
            .ToList(),
    };

    public byte[] ToJsonBytes() => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, JsonOptions));

    public string ToCanonicalString() => JsonSerializer.Serialize(this, JsonOptions);

    public static PaperbunkrSidecar? TryParse(byte[] json)
    {
        try
        {
            return JsonSerializer.Deserialize<PaperbunkrSidecar>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
