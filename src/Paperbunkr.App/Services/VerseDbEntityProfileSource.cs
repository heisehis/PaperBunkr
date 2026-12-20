using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public sealed record VerseDbEntityMatch(ComicMetadataEntityKind Kind, string Id, string Name, string Detail, string Url);

public sealed record VerseDbEntityProfile(ComicMetadataEntityKind Kind, string Id, string Name, string Url, EntityProfile Profile)
{
    public bool CanPersist => Profile.EffectiveCachePolicy.ShouldPersist;

    public VerseDbResponseCacheMetadata? CacheMetadata { get; init; }
}

public enum VerseDbRelationKind
{
    Teams = 0,
    Characters = 1,
    Series = 2,
    Credits = 3,
}

public sealed record VerseDbRelatedItem(string Id, ComicMetadataEntityKind Kind, string Name, string? Detail, string? ImageUrl)
{
    public string? Url { get; init; }

    public string? Role { get; init; }
}

public sealed record VerseDbRelatedPage(
    IReadOnlyList<VerseDbRelatedItem> Items,
    int? Total,
    int? NextPage,
    int Page,
    VerseDbResponseCacheMetadata CacheMetadata)
{
    public bool CanPersist => !CacheMetadata.NoStore;
}

public sealed class VerseDbEntityProfileSource(VerseDbClient client) : IEntityProfileSource
{
    private static readonly ComicMetadataEntityKind[] SupportedKinds =
    [
        ComicMetadataEntityKind.Character,
        ComicMetadataEntityKind.Team,
        ComicMetadataEntityKind.Creator,
        ComicMetadataEntityKind.Publisher,
    ];

    public async Task<IReadOnlyList<VerseDbEntityMatch>> SearchAsync(
        ComicMetadataEntityKind kind, string query, CancellationToken cancellationToken)
    {
        if (!Supports(kind) || string.IsNullOrWhiteSpace(query)) return Array.Empty<VerseDbEntityMatch>();

        JsonObject? response = await client.SearchEntitiesAsync(
            kind, query.Trim(), page: 1, limit: 20, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return VerseDbEntityProfileMapper.SearchMatches(kind, response);
    }

    public async Task<VerseDbEntityProfile?> GetAsync(
        ComicMetadataEntityKind kind, string id, CancellationToken cancellationToken)
    {
        if (!Supports(kind) || string.IsNullOrWhiteSpace(id)) return null;

        VerseDbResponse response = await client.GetEntityResponseAsync(kind, id.Trim(), cancellationToken).ConfigureAwait(false);
        if (response.CacheMetadata.StatusCode == 404) return null;
        JsonObject? data = response.Body?["data"] as JsonObject;
        if (data is null) return null;

        EntityProfile profile = VerseDbEntityProfileMapper.Profile(kind, data, response.CacheMetadata);
        string externalId = VerseDbEntityProfileMapper.Text(data["id"]) ?? id.Trim();
        string name = VerseDbEntityProfileMapper.Text(data["name"]) ?? VerseDbEntityProfileMapper.Text(data["display_name"]) ?? string.Empty;
        if (name.Length == 0) return null;
        string url = VerseDbEntityProfileMapper.PublicUrl(kind, externalId, VerseDbEntityProfileMapper.Text(data["slug"]));
        return new VerseDbEntityProfile(kind, externalId, name, url, profile) { CacheMetadata = response.CacheMetadata };
    }

    public async Task<VerseDbRelatedPage?> GetRelatedPageAsync(
        ComicMetadataEntityKind ownerKind,
        string externalId,
        VerseDbRelationKind relation,
        int page,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(externalId)
            || !VerseDbEntityRelationMapper.TryMap(ownerKind, relation, out EntityRelationKind dataRelation)) return null;

        VerseDbResponse response = await client.GetRelatedResponseAsync(
            ownerKind, externalId.Trim(), dataRelation, page: Math.Max(1, page), limit: 50,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (response.CacheMetadata.StatusCode == 404 || response.Body is null) return null;

        int currentPage = VerseDbEntityProfileMapper.Integer(response.Body["meta"]?["current_page"]) ?? Math.Max(1, page);
        int? total = VerseDbEntityProfileMapper.Integer(response.Body["meta"]?["total"]);
        int? lastPage = VerseDbEntityProfileMapper.Integer(response.Body["meta"]?["last_page"]);
        int? nextPage = currentPage < (lastPage ?? currentPage) ? currentPage + 1 : null;
        IReadOnlyList<VerseDbRelatedItem> items = VerseDbEntityRelationMapper.Items(ownerKind, relation, response.Body);
        return new VerseDbRelatedPage(items, total, nextPage, currentPage, response.CacheMetadata);
    }

    public async Task<EntityProfile?> GetEntityProfileAsync(
        ComicMetadataEntityKind kind, string externalId, CancellationToken cancellationToken) =>
        (await GetAsync(kind, externalId, cancellationToken).ConfigureAwait(false))?.Profile;

    private static bool Supports(ComicMetadataEntityKind kind) => SupportedKinds.Contains(kind);
}
