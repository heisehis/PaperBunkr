using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed record RelationSearchResult(MediaRelationEndpointKind Kind, int? SeriesId, int? CollectionId, string Name);
