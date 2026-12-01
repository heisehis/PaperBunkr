namespace Paperbunkr.Data.ReadingLists.Sources;

public interface IReadingListSource
{
    string SourceKey { get; }

    string DisplayName { get; }

    bool RequiresCredentials { get; }

    bool HasBrowsableCatalog { get; }

    Task<IReadOnlyList<ArcSearchResult>> SearchAsync(string query, CancellationToken cancellationToken);

    Task<IReadOnlyList<ArcIssue>> GetArcIssuesInOrderAsync(string arcId, CancellationToken cancellationToken);

    async Task<ArcEntryList> GetArcEntriesAsync(string arcId, CancellationToken cancellationToken) =>
        new(await GetArcIssuesInOrderAsync(arcId, cancellationToken).ConfigureAwait(false), Array.Empty<string>());

    Task<ArcOverviewInfo?> GetArcOverviewAsync(string arcId, CancellationToken cancellationToken);
}

public sealed class ReadingListSourceException : Exception
{
    public ReadingListSourceException(string sourceDisplayName, string message)
        : base(message)
    {
        SourceDisplayName = sourceDisplayName;
    }

    public string SourceDisplayName { get; }
}
