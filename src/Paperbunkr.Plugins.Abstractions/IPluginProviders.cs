namespace Paperbunkr.Plugins;

public sealed record PluginMetadataMatch(string Id, string Title, string? Url = null, string? Detail = null);

public sealed record PluginSeriesMetadata
{
    public string? Title { get; init; }
    public string? Description { get; init; }
    public IReadOnlyList<string> Genres { get; init; } = Array.Empty<string>();

    public string? Status { get; init; }

    public string? Publisher { get; init; }
    public int? StartYear { get; init; }
    public string? CoverUrl { get; init; }
    public string? Url { get; init; }
}

public sealed record PluginCoverRequest(string SeriesName, string? Number, int? Year, int? IssueId, int? SeriesId);

public sealed record PluginCover(string ThumbnailUrl, string FullUrl, string? Label = null);

public sealed record PluginArc(string Id, string Name, string? Publisher = null, int? Year = null);

public sealed record PluginArcEntry(string Series, string Number, string? Volume = null, int? Year = null);

public interface IPluginProviders
{
    void RegisterMetadata(
        string displayName,
        Func<string, CancellationToken, Task<IReadOnlyList<PluginMetadataMatch>>> search,
        Func<string, CancellationToken, Task<PluginSeriesMetadata?>> get);

    void RegisterCovers(string displayName, Func<PluginCoverRequest, CancellationToken, Task<IReadOnlyList<PluginCover>>> getCovers);

    void RegisterArcSource(
        string displayName,
        bool browsable,
        Func<string, CancellationToken, Task<IReadOnlyList<PluginArc>>> search,
        Func<string, CancellationToken, Task<IReadOnlyList<PluginArcEntry>>> getEntries);
}

public sealed class UnavailablePluginProviders : IPluginProviders
{
    public static UnavailablePluginProviders Instance { get; } = new();

    public void RegisterMetadata(string displayName, Func<string, CancellationToken, Task<IReadOnlyList<PluginMetadataMatch>>> search, Func<string, CancellationToken, Task<PluginSeriesMetadata?>> get)
    {
    }

    public void RegisterCovers(string displayName, Func<PluginCoverRequest, CancellationToken, Task<IReadOnlyList<PluginCover>>> getCovers)
    {
    }

    public void RegisterArcSource(string displayName, bool browsable, Func<string, CancellationToken, Task<IReadOnlyList<PluginArc>>> search, Func<string, CancellationToken, Task<IReadOnlyList<PluginArcEntry>>> getEntries)
    {
    }
}
