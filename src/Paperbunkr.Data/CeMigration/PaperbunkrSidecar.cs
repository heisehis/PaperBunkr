using System;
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

    public void ApplyTo(Issue issue, bool onlyIfBlank = false)
    {
        bool Takes(object? current, object? incoming) => incoming is not null && (!onlyIfBlank || current is null);

        if (Takes(issue.Rating, Rating) && float.IsFinite(Rating!.Value)) issue.Rating = Rating;
        if (Takes(issue.IsFinalIssue, IsFinalIssue)) issue.IsFinalIssue = IsFinalIssue;
        if (Takes(issue.StoryArcNumber, StoryArcNumber)) issue.StoryArcNumber = StoryArcNumber;
        if (Takes(issue.BookAge, BookAge)) issue.BookAge = BookAge;
        if (Takes(issue.BookCollectionStatus, BookCollectionStatus)) issue.BookCollectionStatus = BookCollectionStatus;
        if (Takes(issue.BookCondition, BookCondition)) issue.BookCondition = BookCondition;
        if (Takes(issue.BookLocation, BookLocation)) issue.BookLocation = BookLocation;
        if (Takes(issue.BookNotes, BookNotes)) issue.BookNotes = BookNotes;
        if (Takes(issue.BookOwner, BookOwner)) issue.BookOwner = BookOwner;
        if (Takes(issue.BookPrice, BookPrice) && float.IsFinite(BookPrice!.Value)) issue.BookPrice = BookPrice;
        if (Takes(issue.BookStore, BookStore)) issue.BookStore = BookStore;

        ApplyTags(issue, onlyIfBlank);
    }

    private void ApplyTags(Issue issue, bool onlyIfBlank)
    {
        var emptyFields = Enum.GetValues<IssueTagField>().Where(f => !issue.HasAny(f)).ToHashSet();
        foreach (var saved in Tags ?? new List<SidecarTag>())
        {
            if (saved is null || string.IsNullOrWhiteSpace(saved.Value) || !Enum.TryParse(saved.Field, out IssueTagField field) || !Enum.IsDefined(field))
            {
                continue;
            }

            string defaultCategory = field == IssueTagField.Genre ? "Genre" : "Uncategorized";
            var tag = issue.Tags.FirstOrDefault(t => t.Field == field && string.Equals(t.Value, saved.Value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (tag is null)
            {
                if (!emptyFields.Contains(field))
                {
                    continue;
                }

                tag = new IssueTag { IssueId = issue.Id, Field = field, Value = saved.Value.Trim(), Category = defaultCategory, Weight = IssueTagWeight.Unset };
                issue.Tags.Add(tag);
            }

            if (!string.IsNullOrWhiteSpace(saved.Category) && (!onlyIfBlank || string.IsNullOrWhiteSpace(tag.Category) || tag.Category == defaultCategory))
            {
                tag.Category = saved.Category;
            }

            if (Enum.TryParse(saved.Weight, out IssueTagWeight weight) && Enum.IsDefined(weight) && weight != IssueTagWeight.Unset
                && (!onlyIfBlank || tag.Weight == IssueTagWeight.Unset))
            {
                tag.Weight = weight;
            }
        }
    }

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
