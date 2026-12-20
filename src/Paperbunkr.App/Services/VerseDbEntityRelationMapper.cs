using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

internal static class VerseDbEntityRelationMapper
{
    public static bool TryMap(ComicMetadataEntityKind ownerKind, VerseDbRelationKind relation, out EntityRelationKind dataRelation)
    {
        dataRelation = (ownerKind, relation) switch
        {
            (ComicMetadataEntityKind.Character, VerseDbRelationKind.Teams) => EntityRelationKind.Teams,
            (ComicMetadataEntityKind.Team, VerseDbRelationKind.Characters) => EntityRelationKind.Characters,
            (ComicMetadataEntityKind.Team, VerseDbRelationKind.Series) => EntityRelationKind.Series,
            (ComicMetadataEntityKind.Creator, VerseDbRelationKind.Series) => EntityRelationKind.Series,
            (ComicMetadataEntityKind.Creator, VerseDbRelationKind.Credits) => EntityRelationKind.Credits,
            (ComicMetadataEntityKind.Publisher, VerseDbRelationKind.Series) => EntityRelationKind.Series,
            (ComicMetadataEntityKind.Publisher, VerseDbRelationKind.Characters) => EntityRelationKind.Characters,
            _ => default,
        };

        return (ownerKind, relation) is
            (ComicMetadataEntityKind.Character, VerseDbRelationKind.Teams)
            or (ComicMetadataEntityKind.Team, VerseDbRelationKind.Characters)
            or (ComicMetadataEntityKind.Team, VerseDbRelationKind.Series)
            or (ComicMetadataEntityKind.Creator, VerseDbRelationKind.Series)
            or (ComicMetadataEntityKind.Creator, VerseDbRelationKind.Credits)
            or (ComicMetadataEntityKind.Publisher, VerseDbRelationKind.Series)
            or (ComicMetadataEntityKind.Publisher, VerseDbRelationKind.Characters);
    }

    public static IReadOnlyList<VerseDbRelatedItem> Items(
        ComicMetadataEntityKind ownerKind, VerseDbRelationKind relation, JsonObject? response)
    {
        ComicMetadataEntityKind itemKind = ItemKind(relation);
        return ((response?["data"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            .Select(item => MapItem(itemKind, ownerKind, relation, item))
            .Where(item => item is not null)
            .Cast<VerseDbRelatedItem>()
            .ToList();
    }

    private static VerseDbRelatedItem? MapItem(
        ComicMetadataEntityKind itemKind,
        ComicMetadataEntityKind ownerKind,
        VerseDbRelationKind relation,
        JsonObject item)
    {
        string? id = VerseDbEntityProfileMapper.Text(item["id"]);
        if (id is null) return null;

        JsonObject? series = item["series"] as JsonObject;
        string? seriesName = VerseDbEntityProfileMapper.FirstText(series?["name"], series?["title"]);
        string? number = VerseDbEntityProfileMapper.FirstText(item["issue_number"], item["number"]);
        string? issueTitle = VerseDbEntityProfileMapper.FirstText(item["name"], item["title"], item["display_name"]);
        string? name = itemKind == ComicMetadataEntityKind.Issue
            ? FirstNonEmpty(seriesName is not null && number is not null ? $"{seriesName} · #{number}" : null,
                seriesName, issueTitle, number is null ? null : $"Issue {number}")
            : VerseDbEntityProfileMapper.FirstText(item["name"], item["display_name"], item["title"]);
        if (name is null) return null;

        string? role = Role(item);
        string detail = relation switch
        {
            VerseDbRelationKind.Credits => Join(
                issueTitle,
                VerseDbEntityProfileMapper.Text(item["cover_date"])),
            VerseDbRelationKind.Series => Join(
                VerseDbEntityProfileMapper.Text(item["start_year"]),
                VerseDbEntityProfileMapper.FirstText(item["publisher_name"], Property(item["publisher"], "name")),
                CountDetail(item["creator_issues_count"], "credited issues"),
                CountDetail(item["cached_issues_count"], "issues")),
            VerseDbRelationKind.Teams => Join(
                VerseDbEntityProfileMapper.Text(item["formation_date"]),
                VerseDbEntityProfileMapper.Text(item["headquarters"]),
                CountDetail(item["members_count"], "members"),
                CountDetail(item["appearances_count"], "appearances")),
            VerseDbRelationKind.Characters when ownerKind == ComicMetadataEntityKind.Team => Join(
                VerseDbEntityProfileMapper.Text(item["real_name"]),
                VerseDbEntityProfileMapper.Text(item["race"]),
                CountDetail(item["appearances_count"], "appearances"),
                VerseDbEntityProfileMapper.Text(item["pivot_joined_date"]) is { } joined ? $"Joined {joined}" : null,
                VerseDbEntityProfileMapper.Text(item["pivot_left_date"]) is { } left ? $"Left {left}" : null,
                VerseDbEntityProfileMapper.FirstText(item["publisher_name"], Property(item["publisher"], "name"))),
            VerseDbRelationKind.Characters => Join(
                VerseDbEntityProfileMapper.Text(item["real_name"]),
                VerseDbEntityProfileMapper.FirstText(item["publisher_name"], Property(item["publisher"], "name"))),
            _ => string.Empty,
        };
        string? image = VerseDbEntityProfileMapper.FirstText(
            Property(item["images"], "profile_md"), Property(item["images"], "cover_md"), item["image_url"], item["cover_url"]);
        string? slug = VerseDbEntityProfileMapper.Text(item["slug"]);
        string url = VerseDbEntityProfileMapper.PublicUrl(itemKind, id, slug);

        return new VerseDbRelatedItem(id, itemKind, name, EmptyToNull(detail), image) { Url = url, Role = role };
    }

    private static ComicMetadataEntityKind ItemKind(VerseDbRelationKind relation) => relation switch
    {
        VerseDbRelationKind.Teams => ComicMetadataEntityKind.Team,
        VerseDbRelationKind.Characters => ComicMetadataEntityKind.Character,
        VerseDbRelationKind.Series => ComicMetadataEntityKind.Series,
        VerseDbRelationKind.Credits => ComicMetadataEntityKind.Issue,
        _ => throw new ArgumentOutOfRangeException(nameof(relation)),
    };

    private static string? Role(JsonObject item)
    {
        string? direct = VerseDbEntityProfileMapper.FirstText(item["pivot_role"], Property(item["role"], "name"), item["role"]);
        if (direct is not null) return direct;
        return EmptyToNull(string.Join(", ", Values(item["roles"]).Where(value => value.Length > 0)));
    }

    private static IEnumerable<string> Values(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (JsonNode? value in array)
            {
                string? text = VerseDbEntityProfileMapper.FirstText(Property(value, "name"), Property(value, "value"), value);
                if (text is not null) yield return text;
            }
        }
        else if (VerseDbEntityProfileMapper.Text(node) is { } text)
        {
            yield return text;
        }
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static JsonNode? Property(JsonNode? node, string name) => node is JsonObject obj ? obj[name] : null;

    private static string? CountDetail(JsonNode? node, string label) =>
        VerseDbEntityProfileMapper.Integer(node) is { } count ? $"{count} {label}" : null;

    private static string Join(params string?[] values) =>
        string.Join(" · ", values.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()));

    private static string? EmptyToNull(string value) => value.Length == 0 ? null : value;
}
