namespace Paperbunkr.Data.Metadata;

public sealed record CbroTimelineOverlapNote(string OriginalText, string TargetName, int? TargetYear = null);

public sealed record CbroTimelineEntry(string ListKey, int Rank, string Name, int? Year, string? Url,
    IReadOnlyList<CbroTimelineOverlapNote>? OverlapNotes = null);

public interface ICbroTimeline
{
    Task<IReadOnlyList<CbroTimelineEntry>> GetEntriesAsync(CancellationToken cancellationToken);
}

public sealed record MetronEventListInfo(string Id, string Name, string? PreviousName, string? NextName);

public sealed record MetronUniverseInfo(int Id, string Name, string? Designation, string? Publisher, string? Description = null);

public interface IMetronUniverses
{
    Task<IReadOnlyList<MetronUniverseInfo>> SearchUniversesAsync(string query, CancellationToken cancellationToken);

    Task<MetronUniverseInfo?> GetUniverseAsync(int universeId, CancellationToken cancellationToken);
}

public interface IMetronEventLists
{
    Task<MetronEventListInfo?> FindEventListAsync(string eventName, CancellationToken cancellationToken);
}
