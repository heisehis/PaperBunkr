namespace Paperbunkr.Daemon.Indexers;

public sealed record IndexerQuery(string SeriesName, string IssueNumber, int? Year = null, int? Volume = null);

public sealed record IndexerRelease
{
    public required string Title { get; init; }
    public required string DownloadUrl { get; init; }
    public long SizeBytes { get; init; }
    public int Seeders { get; init; }
    public int Peers { get; init; }
    public string? Indexer { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
    public string? Guid { get; init; }
}

public sealed record ConnectionTestResult(bool Success, string Message)
{
    public static ConnectionTestResult Ok(string message) => new(true, message);
    public static ConnectionTestResult Fail(string message) => new(false, message);
}

public sealed class IndexerException(string message, Exception? inner = null) : Exception(message, inner);

public interface IIndexerClient
{
    Task<IReadOnlyList<IndexerRelease>> SearchAsync(string queryText, CancellationToken cancellationToken);

    Task<ConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken);
}
