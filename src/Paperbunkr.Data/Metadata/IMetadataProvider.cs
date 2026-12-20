using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public interface IMetadataProvider
{
    ExternalMetadataProvider ProviderKey { get; }

    Task<IReadOnlyList<MetadataSearchResult>> SearchAsync(string query, CancellationToken cancellationToken);

    Task<ExternalMediaMetadata?> GetAsync(string externalId, CancellationToken cancellationToken);
}

public sealed record MetadataSearchResult(string ExternalId, string Title, string? Url);

public interface IMultiCoverProvider
{
    Task<IReadOnlyList<CoverCandidate>> GetCoverCandidatesAsync(string externalId, CancellationToken cancellationToken);
}

public sealed record CoverCandidate(string ThumbnailUrl, string FullUrl, string Type, string? Source);

public interface IRelationsProvider
{
    Task<IReadOnlyList<ProviderRelation>> GetRelationsAsync(string externalId, CancellationToken cancellationToken);
}

public sealed record ProviderRelation(string TargetExternalId, string TargetTitle, string? TargetUrl, RelationType Type);

public sealed class MetadataProviderUnavailableException : Exception
{
}

public sealed record ExternalMediaMetadata(
    string ExternalId,
    string Title,
    string? Url,
    string? Description,
    string? Status,
    int? ChapterCount,
    int? VolumeCount,
    string? TitleEnglish = null,
    string? TitleRomaji = null,
    string? TitleNative = null,
    string? Genre = null,
    string? CoverImageUrl = null,
    string? Creator = null,
    int? PublicationYear = null,
    string? PublicationFormat = null,
    string? Demographic = null,
    IReadOnlyList<(ExternalMetadataProvider Provider, string ExternalId)>? CrossReferences = null,
    IReadOnlyList<string>? GenreTags = null,
    IReadOnlyList<(string Value, string Category)>? OtherTags = null,
    string? CountryOfOrigin = null,
    string? OriginalLanguage = null,
    IReadOnlyList<ProviderTag>? WeightedTags = null,
    IReadOnlyList<string>? Authors = null,
    IReadOnlyList<string>? Artists = null,
    IReadOnlyList<ProviderPublisher>? Publishers = null,
    string? ContentRating = null,
    double? Rating = null,
    IReadOnlyList<string>? AlternateTitles = null,
    string? MergedWithId = null,
    ProviderPublicationDate? PublicationStart = null,
    ProviderPublicationDate? PublicationEnd = null,
    int? Popularity = null,
    IReadOnlyDictionary<string, string>? AdditionalIdentifiers = null,
    int? RatingVoteCount = null,
    string? Medium = null,
    string? Format = null,
    string? PublicationType = null,
    string? Imprint = null);

public sealed record ProviderPublicationDate(int? Year, int? Month = null, int? Day = null);

public sealed record ProviderTag(string Name, string Category, IssueTagWeight Weight, bool IsGenre, bool IsSpoiler);

public sealed record ProviderPublisher(string Name, string? Language, string? Type);
