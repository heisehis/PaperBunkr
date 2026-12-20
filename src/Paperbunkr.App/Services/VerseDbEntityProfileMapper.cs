using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

internal static class VerseDbEntityProfileMapper
{
    private static IEnumerable<JsonObject> Items(JsonObject? response) =>
        (response?["data"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>();

    public static IReadOnlyList<VerseDbEntityMatch> SearchMatches(ComicMetadataEntityKind kind, JsonObject? response) =>
        Items(response).Select(item => Match(kind, item)).Where(match => match is not null).Cast<VerseDbEntityMatch>().ToList();

    public static EntityProfile Profile(
        ComicMetadataEntityKind kind,
        JsonObject data,
        VerseDbResponseCacheMetadata metadata)
    {
        string? image = FirstText(data["images"]?["profile_md"], data["photo_url"], data["image_url"], data["logo_url"]);
        string? description = FirstText(data["biography"], data["description"], data["bio"]);
        string? originalLocale = Text(data["original_locale"]);
        List<string> aliases = Values(data["aliases"]).Select(value => value.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var facts = new List<ProfileFact>();

        AddLocalizedNames(facts, data["name_i18n"], originalLocale);
        AddLocalizedProfileAliases(facts, data, originalLocale);
        AddLocalizedField(facts, EntityFactKind.RealName, data["real_name_i18n"], originalLocale);
        if (originalLocale is not null)
            facts.Add(new ProfileFact(EntityFactKind.OriginalLanguage, originalLocale, LanguageCode: originalLocale, IsOriginalLanguage: true));
        switch (kind)
        {
            case ComicMetadataEntityKind.Character:
                AddFacts(facts, EntityFactKind.RealName, data["real_name"]);
                AddFacts(facts, EntityFactKind.AlterEgo, data["alter_ego"]);
                AddBoolean(facts, EntityFactKind.IsRealPerson, data["is_real_person"]);
                AddFacts(facts, EntityFactKind.RightsStatus, data["rights_status"]);
                AddFacts(facts, EntityFactKind.Gender, data["gender"]);
                AddFacts(facts, EntityFactKind.Birthday, data["birthday"]);
                AddFacts(facts, EntityFactKind.Race, data["race"]);
                AddFacts(facts, EntityFactKind.Birthplace, FirstNode(data["birth_place"], data["birthplace"]));
                AddFacts(facts, EntityFactKind.Occupation, data["occupation"]);
                AddFacts(facts, EntityFactKind.Height, data["height"]);
                AddFacts(facts, EntityFactKind.Weight, data["weight"]);
                AddFacts(facts, EntityFactKind.Citizenship, data["citizenship"]);
                AddFacts(facts, EntityFactKind.Education, data["education"]);
                AddFacts(facts, EntityFactKind.EyeColor, data["eye_color"]);
                AddFacts(facts, EntityFactKind.HairColor, data["hair_color"]);
                AddFacts(facts, EntityFactKind.Publisher, FirstNode(Property(data["publisher"], "name"), data["publisher_name"]));
                AddFacts(facts, EntityFactKind.Role, data["roles"] ?? data["role"]);
                AddFacts(facts, EntityFactKind.Power, data["powers"]);
                AddFacts(facts, EntityFactKind.Weakness, data["weaknesses"]);
                AddFacts(facts, EntityFactKind.Equipment, data["equipment"]);
                AddFacts(facts, EntityFactKind.Ability, data["abilities"]);
                AddCount(facts, EntityFactKind.AppearanceCount, data["appearances_count"]);
                AddCount(facts, EntityFactKind.SeriesCount, data["series_count"]);
                AddCount(facts, EntityFactKind.TeamCount, data["teams_count"]);
                AddCount(facts, EntityFactKind.StoryArcCount, data["story_arcs_count"]);
                break;
            case ComicMetadataEntityKind.Team:
                AddFacts(facts, EntityFactKind.FormationDate, data["formation_date"]);
                AddFacts(facts, EntityFactKind.DisbandedDate, data["disbanded_date"]);
                AddFacts(facts, EntityFactKind.Headquarters, data["headquarters"]);
                AddCount(facts, EntityFactKind.MemberCount, data["members_count"]);
                AddCount(facts, EntityFactKind.SeriesCount, data["series_count"]);
                AddCount(facts, EntityFactKind.AppearanceCount, data["appearances_count"]);
                AddCount(facts, EntityFactKind.PublicListCount, data["lists_count"]);
                break;
            case ComicMetadataEntityKind.Creator:
                AddFacts(facts, EntityFactKind.Role, data["roles"] ?? data["role"]);
                AddFacts(facts, EntityFactKind.Gender, data["gender"]);
                AddFacts(facts, EntityFactKind.BirthDate, data["birth"]);
                AddFacts(facts, EntityFactKind.DeathDate, data["death"]);
                AddFacts(facts, EntityFactKind.Birthplace, FirstNode(data["birth_place"], data["birthplace"]));
                AddFacts(facts, EntityFactKind.Country, data["country"]);
                AddAwards(facts, data["awards"]);
                AddLinks(facts, data["links"]);
                break;
            case ComicMetadataEntityKind.Publisher:
                AddFacts(facts, EntityFactKind.FoundedYear, data["founded_year"]);
                AddFacts(facts, EntityFactKind.FirstPublishedYear, data["first_published_year"]);
                AddFacts(facts, EntityFactKind.Headquarters, data["headquarters"]);
                AddFacts(facts, EntityFactKind.ParentCompany, FirstNode(Property(data["parent_company"], "name"), data["parent_company"]));
                AddFacts(facts, EntityFactKind.Website, data["website"]);
                AddFacts(facts, EntityFactKind.Status, data["status"]);
                break;
        }

        AddFacts(facts, EntityFactKind.Description, description);
        AddFacts(facts, EntityFactKind.ImageUrl, image);
        EntityProfileCachePolicy cachePolicy = new(
            CanPersist: !metadata.NoStore,
            NoStore: metadata.NoStore,
            NoCache: metadata.NoCache,
            ETag: metadata.ETag,
            FreshUntil: metadata.FreshUntil,
            ExpiresAt: metadata.ExpiresAt);
        return new EntityProfile(image, description, aliases, facts, CachePolicy: cachePolicy);
    }

    public static int? Integer(JsonNode? node)
    {
        if (node is null) return null;
        return int.TryParse(node.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
    }

    public static string? Text(JsonNode? node)
    {
        if (node is null || node is JsonObject or JsonArray) return null;
        string value = node.ToString().Trim();
        return value.Length == 0 ? null : value;
    }

    public static string? FirstText(params JsonNode?[] nodes) => nodes.Select(Text).FirstOrDefault(value => value is not null);

    public static string PublicUrl(ComicMetadataEntityKind kind, string id, string? slug)
    {
        string route = kind switch
        {
            ComicMetadataEntityKind.Character => "character",
            ComicMetadataEntityKind.Team => "team",
            ComicMetadataEntityKind.Creator => "creator",
            ComicMetadataEntityKind.Publisher => "publisher",
            ComicMetadataEntityKind.Series => "series",
            ComicMetadataEntityKind.Issue => "issue",
            _ => string.Empty,
        };
        string path = slug is null
            ? $"{route}/{Uri.EscapeDataString(id)}"
            : $"{route}/{Uri.EscapeDataString(id)}/{Uri.EscapeDataString(slug)}";
        return $"https://versedb.com/{path}";
    }

    private static VerseDbEntityMatch? Match(ComicMetadataEntityKind kind, JsonObject item)
    {
        string? id = Text(item["id"]);
        string? name = FirstText(item["name"], item["display_name"]);
        if (id is null || name is null) return null;

        string detail = kind switch
        {
            ComicMetadataEntityKind.Character => Join(FirstText(item["real_name"], item["alter_ego"]),
                FirstText(item["publisher_name"], Property(item["publisher"], "name"))),
            ComicMetadataEntityKind.Team => Join(FirstText(item["headquarters"]), CountDetail(item["members_count"], "members")),
            ComicMetadataEntityKind.Creator => Join(RoleText(item), FirstText(item["country"])),
            ComicMetadataEntityKind.Publisher => Join(FirstText(item["headquarters"]), FirstText(item["founded_year"])),
            _ => string.Empty,
        };
        return new VerseDbEntityMatch(kind, id, name, detail, PublicUrl(kind, id, Text(item["slug"])));
    }

    private static void AddLocalizedNames(List<ProfileFact> facts, JsonNode? node, string? originalLocale)
    {
        if (node is not JsonObject values) return;
        foreach ((string language, JsonNode? value) in values)
        {
            string? text = FirstText(Property(value, "value"), value);
            if (text is null) continue;
            string detail = Join(FirstText(Property(value, "reading")), FirstText(Property(value, "source")));
            facts.Add(new ProfileFact(EntityFactKind.LocalizedName, text, EmptyToNull(detail),
                LanguageCode: language, IsOriginalLanguage: string.Equals(language, originalLocale, StringComparison.OrdinalIgnoreCase)));
        }
    }

    private static void AddLocalizedProfileAliases(List<ProfileFact> facts, JsonObject profile, string? originalLocale)
    {
        if (profile["aliases_i18n"] is not JsonObject values) return;
        foreach ((string language, JsonNode? value) in values)
        {
            foreach ((string alias, string? detail) in Values(value))
                facts.Add(new ProfileFact(EntityFactKind.Alias, alias, detail, LanguageCode: language,
                    IsOriginalLanguage: string.Equals(language, originalLocale, StringComparison.OrdinalIgnoreCase)));
        }
    }

    private static void AddLocalizedField(List<ProfileFact> facts, EntityFactKind kind, JsonNode? node, string? originalLocale = null)
    {
        if (node is not JsonObject values) return;
        foreach ((string language, JsonNode? value) in values)
        {
            string? text = FirstText(Property(value, "value"), value);
            if (text is null) continue;
            string detail = Join(FirstText(Property(value, "reading")), FirstText(Property(value, "source")));
            facts.Add(new ProfileFact(kind, text, EmptyToNull(detail), LanguageCode: language,
                IsOriginalLanguage: string.Equals(language, originalLocale, StringComparison.OrdinalIgnoreCase)));
        }
    }

    private static void AddFacts(List<ProfileFact> facts, EntityFactKind kind, JsonNode? node)
    {
        foreach ((string value, string? detail) in Values(node))
            facts.Add(new ProfileFact(kind, value, detail));
    }

    private static void AddNamedFacts(List<ProfileFact> facts, EntityFactKind kind, JsonNode? node, params string[] detailFields)
    {
        foreach (JsonNode? item in node as JsonArray ?? new JsonArray())
        {
            string? value = item is JsonObject obj
                ? FirstText(obj["name"], obj["title"], obj["value"], obj["label"])
                : Text(item);
            if (value is null) continue;
            string detail = Join(detailFields.Select(field => item?[field]).Select(Text).ToArray());
            facts.Add(new ProfileFact(kind, value, EmptyToNull(detail)));
        }
    }

    private static void AddAwards(List<ProfileFact> facts, JsonNode? node)
    {
        foreach (JsonNode? item in node as JsonArray ?? new JsonArray())
        {
            string? name = FirstText(item?["name"]);
            string? year = FirstText(item?["year"]);
            if (name is not null) facts.Add(new ProfileFact(EntityFactKind.Award, name, year));
            string? originalLocale = Text(item?["original_locale"]);
            AddLocalizedAwardNames(facts, item?["name_i18n"], originalLocale, year);
            AddLocalizedAwardAliases(facts, item?["aliases_i18n"], originalLocale, year);
        }
    }

    private static void AddLocalizedAwardNames(List<ProfileFact> facts, JsonNode? node, string? originalLocale, string? year)
    {
        if (node is not JsonObject values) return;
        foreach ((string language, JsonNode? value) in values)
        {
            string? text = FirstText(Property(value, "value"), value);
            if (text is null) continue;
            string detail = Join(FirstText(Property(value, "reading")), FirstText(Property(value, "source")), year);
            facts.Add(new ProfileFact(EntityFactKind.Award, text, EmptyToNull(detail), LanguageCode: language,
                IsOriginalLanguage: string.Equals(language, originalLocale, StringComparison.OrdinalIgnoreCase)));
        }
    }

    private static void AddLocalizedAwardAliases(List<ProfileFact> facts, JsonNode? node, string? originalLocale, string? year)
    {
        if (node is not JsonObject values) return;
        foreach ((string language, JsonNode? value) in values)
        {
            foreach ((string alias, _) in Values(value))
            {
                string detail = Join("Alternate name", year);
                facts.Add(new ProfileFact(EntityFactKind.Award, alias, EmptyToNull(detail), LanguageCode: language,
                    IsOriginalLanguage: string.Equals(language, originalLocale, StringComparison.OrdinalIgnoreCase)));
            }
        }
    }

    private static void AddLinks(List<ProfileFact> facts, JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                string? url = FirstText(item?["url"], item?["href"]);
                if (url is null) continue;
                string? label = FirstText(item?["type"], item?["label"], item?["name"]);
                facts.Add(new ProfileFact(EntityFactKind.Link, url, label));
            }
            return;
        }

        if (node is JsonObject links)
        {
            foreach ((string label, JsonNode? value) in links)
            {
                string? url = value is JsonObject obj ? FirstText(obj["url"], obj["href"], obj["value"]) : Text(value);
                if (url is not null) facts.Add(new ProfileFact(EntityFactKind.Link, url, label));
            }
            return;
        }

        AddNamedFacts(facts, EntityFactKind.Link, node, "label", "name");
    }

    private static void AddCount(List<ProfileFact> facts, EntityFactKind kind, JsonNode? node)
    {
        int? count = Integer(node);
        if (count is not null)
            facts.Add(new ProfileFact(kind, count.Value.ToString(CultureInfo.InvariantCulture), Count: count.Value));
    }

    private static void AddBoolean(List<ProfileFact> facts, EntityFactKind kind, JsonNode? node)
    {
        if (node is null) return;
        if (bool.TryParse(node.ToString(), out bool value))
            facts.Add(new ProfileFact(kind, value ? "Yes" : "No"));
    }

    private static IEnumerable<(string Value, string? Detail)> Values(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is JsonObject obj)
                {
                    string? value = FirstText(obj["name"], obj["value"], obj["label"], obj["title"], obj["url"]);
                    if (value is null) continue;
                    string detail = Join(FirstText(obj["role"]), FirstText(obj["year"]), FirstText(obj["date"]));
                    yield return (value, EmptyToNull(detail));
                }
                else if (Text(item) is { } text)
                {
                    yield return (text, null);
                }
            }
            yield break;
        }

        if (node is JsonObject valueObject)
        {
            string? value = FirstText(valueObject["name"], valueObject["value"], valueObject["label"], valueObject["title"]);
            if (value is not null) yield return (value, FirstText(valueObject["detail"]));
            yield break;
        }

        if (Text(node) is { } scalar) yield return (scalar, null);
    }

    private static JsonNode? FirstNode(params JsonNode?[] nodes) => nodes.FirstOrDefault(node => node is not null);

    private static JsonNode? Property(JsonNode? node, string name) => node is JsonObject obj ? obj[name] : null;

    private static string RoleText(JsonObject item)
    {
        var roles = new List<string>();
        if (FirstText(Property(item["role"], "name"), item["role"]) is { } primary) roles.Add(primary);
        roles.AddRange(Values(item["roles"]).Select(value => value.Value));
        return string.Join(", ", roles.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static string? CountDetail(JsonNode? node, string label) =>
        Integer(node) is { } count ? $"{count} {label}" : null;

    private static string Join(params string?[] values) =>
        string.Join(" · ", values.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()));

    private static string? EmptyToNull(string value) => value.Length == 0 ? null : value;
}
