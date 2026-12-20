using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata.EventEnrichment;

namespace Paperbunkr.Data.ComicVine;

public sealed record ProfileFact(EntityFactKind Kind, string Value, string? Detail = null, int? Count = null,
    string? LanguageCode = null, bool IsOriginalLanguage = false);

public sealed record EntityProfile(string? ImageUrl, string? Description, IReadOnlyList<string> Aliases, IReadOnlyList<ProfileFact>? Facts = null,
    int? ComicVineId = null, int? FirstIssueId = null, EntityProfileCachePolicy? CachePolicy = null)
{
    public EntityProfileCachePolicy EffectiveCachePolicy => CachePolicy ?? EntityProfileCachePolicy.Persistable;
}

public sealed record EntityProfileCachePolicy(bool CanPersist = true, bool NoStore = false, bool NoCache = false,
    string? ETag = null, DateTimeOffset? FreshUntil = null, DateTimeOffset? ExpiresAt = null)
{
    public static EntityProfileCachePolicy Persistable { get; } = new();

    public bool ShouldPersist => CanPersist && !NoStore;
}

public sealed record CatalogItem(int IssueId, int? SeriesId, string SeriesName, int? SeriesStartYear, string Number, DateTime? CoverDate, DateTime? StoreDate, string? ImageUrl);

public sealed record CatalogPage(IReadOnlyList<CatalogItem> Items, int Total, string? Next);

public interface IEntityCatalogSource
{
    Task<CatalogPage> GetEntityIssuesAsync(ComicMetadataEntityKind kind, string externalId, string? page, CancellationToken cancellationToken);
}

public interface IEntityProfileSource
{
    Task<EntityProfile?> GetEntityProfileAsync(ComicMetadataEntityKind kind, string externalId, CancellationToken cancellationToken);
}

public static class EntityProfileParser
{
    public static string? MetronPath(ComicMetadataEntityKind kind) => kind switch
    {
        ComicMetadataEntityKind.Character => "character",
        ComicMetadataEntityKind.Team => "team",
        ComicMetadataEntityKind.Creator => "creator",
        _ => null,
    };

    public static (string Resource, string Prefix)? ComicVineResource(ComicMetadataEntityKind kind) => kind switch
    {
        ComicMetadataEntityKind.Character => ("character", "4005"),
        ComicMetadataEntityKind.Team => ("team", "4060"),
        ComicMetadataEntityKind.Creator => ("person", "4040"),
        ComicMetadataEntityKind.Location => ("location", "4020"),
        _ => null,
    };

    public static EntityProfile? FromMetron(JsonNode? root)
    {
        if (root is not JsonObject o || o["name"] is null)
        {
            return null;
        }

        string? image = Text(o["image"]);
        string? description = EventDescriptionText.Overview(Text(o["desc"]));
        var aliases = o["alias"] is JsonArray list
            ? list.Select(Text).Where(a => a is not null).Select(a => a!).ToList()
            : Split(Text(o["alias"]));
        var facts = new List<ProfileFact>();
        Add(facts, EntityFactKind.Creator, o["creators"]);
        Add(facts, EntityFactKind.Team, o["teams"]);
        if (Text(o["birth"]) is { } born) facts.Add(new ProfileFact(EntityFactKind.Born, born));
        if (Text(o["resource_url"]) is { } link) facts.Add(new ProfileFact(EntityFactKind.Link, link));
        var cleanedAliases = Clean(aliases);
        AddProfileFacts(facts, description, image, cleanedAliases);
        return new EntityProfile(image, description, cleanedAliases, facts, Number(o["cv_id"]) is > 0 and var cvId ? cvId : null);
    }

    public static EntityProfile? FromComicVine(JsonNode? root)
    {
        if (root?["results"] is not JsonObject o)
        {
            return null;
        }

        string? image = o["image"] is JsonObject img
            ? Text(img["medium_url"]) ?? Text(img["super_url"]) ?? Text(img["screen_large_url"]) ?? Text(img["original_url"])
            : null;
        if (image is not null && image.Contains("/img/blank.png", StringComparison.OrdinalIgnoreCase))
        {
            image = null;
        }

        string? description = EventDescriptionText.Overview(Text(o["deck"]));
        var facts = new List<ProfileFact>();
        if (Text(o["real_name"]) is { } realName) facts.Add(new ProfileFact(EntityFactKind.RealName, realName));
        if (o["origin"] is JsonObject origin && Text(origin["name"]) is { } originName) facts.Add(new ProfileFact(EntityFactKind.Origin, originName));
        Add(facts, EntityFactKind.Power, o["powers"]);
        Add(facts, EntityFactKind.Creator, o["creators"]);
        Add(facts, EntityFactKind.Team, o["teams"]);
        Add(facts, EntityFactKind.Member, o["characters"]);
        Add(facts, EntityFactKind.Ally, o["character_friends"]);
        Add(facts, EntityFactKind.Enemy, o["character_enemies"]);
        if (Text(o["birth"]) is { } born) facts.Add(new ProfileFact(EntityFactKind.Born, born));
        if (Text(o["site_detail_url"]) is { } link) facts.Add(new ProfileFact(EntityFactKind.Link, link));
        var aliases = Clean(Split(Text(o["aliases"])));
        AddProfileFacts(facts, description, image, aliases);
        return new EntityProfile(image, description, aliases, facts, FirstIssueId: Number(o["first_appeared_in_issue"]?["id"]));
    }

    public static ProfileFact? DebutFromComicVine(JsonNode? root)
    {
        if (root?["results"] is not JsonObject o || Text(o["volume"]?["name"]) is not { } series || Text(o["cover_date"]) is not { } date)
        {
            return null;
        }

        string? number = Text(o["issue_number"]);
        return new ProfileFact(EntityFactKind.Debut, number is null ? series : $"{series} #{number}", date);
    }

    public static CatalogPage CatalogFromMetron(JsonNode? root)
    {
        var items = new List<CatalogItem>();
        foreach (var node in (root?["results"] as JsonArray) ?? new JsonArray())
        {
            if (node is not JsonObject o || Number(o["id"]) is not int id) continue;
            var series = o["series"] as JsonObject;
            items.Add(new CatalogItem(id, Number(series?["id"]), Text(series?["name"]) ?? string.Empty, Number(series?["year_began"]),
                o["number"]?.ToString().Trim() ?? string.Empty, Date(o["cover_date"]), Date(o["store_date"]), Text(o["image"])));
        }

        return new CatalogPage(items, Number(root?["count"]) ?? items.Count, Text(root?["next"]));
    }

    private static int? Number(JsonNode? node) => node is not null && int.TryParse(node.ToString(), out int value) ? value : null;

    private static DateTime? Date(JsonNode? node) =>
        Text(node) is { } text && DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date) ? date : null;

    private static void Add(List<ProfileFact> facts, EntityFactKind kind, JsonNode? list)
    {
        foreach (var node in (list as JsonArray) ?? new JsonArray())
        {
            if (node is JsonObject o && Text(o["name"]) is { } name) facts.Add(new ProfileFact(kind, name));
        }
    }

    private static void AddProfileFacts(List<ProfileFact> facts, string? description, string? image,
        IReadOnlyList<string> aliases)
    {
        if (description is not null) facts.Add(new ProfileFact(EntityFactKind.Description, description));
        facts.AddRange(aliases.Select(alias => new ProfileFact(EntityFactKind.Alias, alias)));
        if (image is not null) facts.Add(new ProfileFact(EntityFactKind.ImageUrl, image));
    }

    private static string? Text(JsonNode? node)
    {
        if (node is not JsonValue value || !value.TryGetValue<string>(out var s))
        {
            return null;
        }

        s = s.Trim();
        return s.Length == 0 ? null : s;
    }

    private static List<string> Split(string? text) =>
        text is null ? new List<string>() : text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();

    private static IReadOnlyList<string> Clean(IEnumerable<string> aliases) =>
        aliases.Select(a => a.Trim()).Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
