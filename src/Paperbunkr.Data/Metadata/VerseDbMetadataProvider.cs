using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed class VerseDbMetadataProvider(VerseDbClient client) : IMetadataProvider
{
    public ExternalMetadataProvider ProviderKey => ExternalMetadataProvider.VerseDB;

    public async Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<MetadataSearchResult>();
        JsonObject? response = await client.SearchSeriesAsync(query.Trim(), cancellationToken).ConfigureAwait(false);
        return Items(response)
            .Where(item => item is not null)
            .Select(item =>
            {
                string id = Text(item!["id"]);
                string title = FirstText(item["display_name"], item["name"], item["original_name"]);
                string? slug = OptionalText(item["slug"]);
                return new MetadataSearchResult(id, title, slug is null ? null : $"https://versedb.com/series/{Uri.EscapeDataString(slug)}");
            })
            .Where(result => result.ExternalId.Length > 0 && result.Title.Length > 0)
            .ToList();
    }

    public async Task<ExternalMediaMetadata?> GetAsync(string externalId, CancellationToken cancellationToken)
    {
        JsonObject? response = await client.GetSeriesAsync(externalId, cancellationToken).ConfigureAwait(false);
        JsonObject? data = response?["data"] as JsonObject;
        if (data is null) return null;

        string id = FirstText(data["id"], JsonValue.Create(externalId));
        string title = FirstText(data["display_name"], data["name"], data["original_name"]);
        string? slug = OptionalText(data["slug"]);
        string? publisher = FirstOptionalText(data["publisher_name"], data["publisher"]?["name"]);
        string? imprint = FirstOptionalText(data["effective_imprint"]?["name"], data["imprint"]?["name"]);
        string? creators = string.Join("; ", (data["creators"] as JsonArray)?.OfType<JsonObject>()
            .Select(creator =>
            {
                string? name = OptionalText(creator["name"]);
                string? role = OptionalText(creator["role"]);
                return string.IsNullOrWhiteSpace(name) ? null : string.IsNullOrWhiteSpace(role) ? name : $"{name} ({role})";
            }).Where(value => !string.IsNullOrWhiteSpace(value)) ?? Enumerable.Empty<string>());
        if (creators.Length == 0) creators = null;
        string? genres = string.Join(", ", (data["genres"] as JsonArray)?.OfType<JsonObject>()
            .Select(genre => OptionalText(genre["name"]))
            .Where(value => !string.IsNullOrWhiteSpace(value)) ?? Enumerable.Empty<string>());
        if (genres.Length == 0) genres = null;
        string? year = OptionalText(data["start_year"]);
        int? publicationYear = int.TryParse(year, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedYear) ? parsedYear : null;
        string? status = OptionalText(data["status"]);
        return new ExternalMediaMetadata(
            ExternalId: id,
            Title: title,
            Url: slug is null ? null : $"https://versedb.com/series/{Uri.EscapeDataString(slug)}",
            Description: FirstOptionalText(data["description"], data["desc"]),
            Status: status,
            ChapterCount: null,
            VolumeCount: null,
            Genre: genres,
            Creator: creators,
            PublicationYear: publicationYear,
            PublicationFormat: OptionalText(data["format"]),
            ContentRating: OptionalText(data["content_rating_label"]),
            Rating: DoubleValue(data["average_rating"]),
            AdditionalIdentifiers: null,
            Medium: OptionalText(data["medium"]),
            Format: OptionalText(data["format"]),
            PublicationType: OptionalText(data["publication_type"]),
            Publishers: publisher is null ? null : new[] { new ProviderPublisher(publisher, null, null) },
            Imprint: imprint);
    }

    private static IEnumerable<JsonObject?> Items(JsonObject? response) =>
        (response?["data"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>();

    private static string Text(JsonNode? value) => OptionalText(value) ?? string.Empty;

    private static string FirstText(params JsonNode?[] values) => values.Select(OptionalText).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static string? FirstOptionalText(params JsonNode?[] values) => values.Select(OptionalText).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string? OptionalText(JsonNode? value)
    {
        if (value is null) return null;
        try { return value.GetValue<string>(); }
        catch (InvalidOperationException) { return value.ToString(); }
    }

    private static double? DoubleValue(JsonNode? value) => double.TryParse(OptionalText(value), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : null;
}
