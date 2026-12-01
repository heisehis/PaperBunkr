using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record MappedProviderType(ContentType? Type, bool QueueOnly, bool Ignored, string? Raw)
{
    public static MappedProviderType Typed(ContentType type, string? raw) => new(type, false, false, raw);

    public static MappedProviderType Weak(ContentType type, string? raw) => new(type, true, false, raw);

    public static MappedProviderType Novel(string? raw) => new(null, false, true, raw);

    public static MappedProviderType Unmapped(string? raw) => new(null, false, false, raw);
}

public static class ProviderContentTypeMapper
{
    public static ReadingMode ReadingModeFor(ContentType type) => type switch
    {
        ContentType.Manga => ReadingMode.RightToLeft,
        ContentType.Manhwa => ReadingMode.Webtoon,
        ContentType.Manhua => ReadingMode.Webtoon,
        _ => ReadingMode.LeftToRight,
    };

    public static MappedProviderType Map(ExternalMetadataProvider provider, ExternalMediaMetadata metadata) => provider switch
    {
        ExternalMetadataProvider.MangaBaka => MapMangaBaka(metadata.PublicationFormat),
        ExternalMetadataProvider.AniList => MapAniList(metadata.PublicationFormat, metadata.CountryOfOrigin),
        ExternalMetadataProvider.MangaDex => MapMangaDex(metadata.OriginalLanguage),
        _ => MappedProviderType.Unmapped(metadata.PublicationFormat),
    };

    public static MappedProviderType MapMangaBaka(string? type)
    {
        string key = (type ?? string.Empty).Trim().ToLowerInvariant();
        return key switch
        {
            "manga" => MappedProviderType.Typed(ContentType.Manga, type),
            "manhwa" => MappedProviderType.Typed(ContentType.Manhwa, type),
            "manhua" => MappedProviderType.Typed(ContentType.Manhua, type),
            "novel" => MappedProviderType.Novel(type),
            "oel" => MappedProviderType.Weak(ContentType.Comic, type),
            _ => MappedProviderType.Unmapped(type),
        };
    }

    public static MappedProviderType MapAniList(string? format, string? countryOfOrigin)
    {
        string fmt = (format ?? string.Empty).Trim().ToUpperInvariant();
        string country = (countryOfOrigin ?? string.Empty).Trim().ToUpperInvariant();

        if (fmt == "NOVEL")
        {
            return MappedProviderType.Novel(format);
        }

        string? raw = string.IsNullOrEmpty(country) ? format : country;
        return country switch
        {
            "JP" => MappedProviderType.Typed(ContentType.Manga, raw),
            "KR" => MappedProviderType.Typed(ContentType.Manhwa, raw),
            "CN" or "TW" or "HK" => MappedProviderType.Typed(ContentType.Manhua, raw),
            "" when fmt == "ONE_SHOT" => MappedProviderType.Typed(ContentType.Manga, raw),
            _ => MappedProviderType.Unmapped(raw),
        };
    }

    public static MappedProviderType MapMangaDex(string? originalLanguage)
    {
        string lang = (originalLanguage ?? string.Empty).Trim().ToLowerInvariant();
        return lang switch
        {
            "ja" => MappedProviderType.Typed(ContentType.Manga, originalLanguage),
            "ko" => MappedProviderType.Typed(ContentType.Manhwa, originalLanguage),
            "zh" or "zh-hk" => MappedProviderType.Typed(ContentType.Manhua, originalLanguage),
            "en" => MappedProviderType.Weak(ContentType.Comic, originalLanguage),
            _ => MappedProviderType.Unmapped(originalLanguage),
        };
    }
}
