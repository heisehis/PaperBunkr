using Paperbunkr.Daemon.Indexers;

namespace Paperbunkr.Daemon.Clients;

public enum DownloadState
{
    Queued,
    Downloading,
    Paused,
    Completed,
    Error,
    Missing,
}

public sealed record DownloadStatus(
    string Hash,
    string Name,
    double Progress,
    DownloadState State,
    long SizeBytes,
    long BytesPerSecond,
    TimeSpan? Eta,
    string? SavePath,
    string? ContentPath);

public sealed record DownloadFile(string Path, long SizeBytes);

public sealed class DownloadClientException(string message, Exception? inner = null) : Exception(message, inner);

public interface IDownloadClient
{
    Task<ConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken);

    Task<string> AddAsync(string downloadUrl, CancellationToken cancellationToken);

    Task<IReadOnlyList<DownloadStatus>> GetStatusAsync(IReadOnlyCollection<string>? hashes, CancellationToken cancellationToken);

    Task<IReadOnlyList<DownloadFile>> GetFilesAsync(string hash, CancellationToken cancellationToken);

    Task<bool> RemoveAsync(string hash, bool deleteFiles, CancellationToken cancellationToken);
}
