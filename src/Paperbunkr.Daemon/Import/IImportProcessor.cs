using Paperbunkr.Daemon.Clients;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Daemon.Import;

public sealed record ImportOutcome(IReadOnlyList<int> ImportedWantedIssueIds, string? Failure = null, BlocklistReason? FailureReason = null)
{
    public bool Success => ImportedWantedIssueIds.Count > 0;

    public bool IsDeferred { get; init; }

    public IReadOnlyList<string> Unmatched { get; init; } = Array.Empty<string>();

    public bool RemoveTorrent { get; init; }

    public static ImportOutcome Failed(string failure, BlocklistReason reason) => new(Array.Empty<int>(), failure, reason);

    public static ImportOutcome Deferred(string message) => new(Array.Empty<int>(), message) { IsDeferred = true };
}

public interface IImportProcessor
{
    Task<ImportOutcome> ImportAsync(int wantedIssueId, DownloadStatus download, IReadOnlyList<DownloadFile> files, CancellationToken cancellationToken);
}

public interface ILibraryIngester
{
    Task<int?> IngestAsync(string filePath, CancellationToken cancellationToken);
}
