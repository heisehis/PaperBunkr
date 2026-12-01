using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public static class MetadataProviderCatalog
{
    public static IMetadataProvider? For(ExternalMetadataProvider provider) => provider switch
    {
        ExternalMetadataProvider.MangaBaka => MangaBakaMetadataProvider.Shared,
        ExternalMetadataProvider.MangaDex => MangaDexMetadataProvider.Shared,
        ExternalMetadataProvider.AniList => new AniListMetadataProvider(AniListHttpClient.Shared),
        _ => null,
    };
}
