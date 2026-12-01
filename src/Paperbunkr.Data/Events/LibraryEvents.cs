using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Events;

[Flags]
public enum ReadingListChangeKind
{
    None = 0,

    Added = 1,

    Removed = 2,

    Reordered = 4,

    Imported = 8,
}

public sealed record LibraryScanCompletedEvent(
    IReadOnlyList<string> FolderPaths,
    int AddedCount,
    int UpdatedCount,
    int SeriesTouched,
    TimeSpan Duration,
    IReadOnlyList<int> AddedItemIds,
    IReadOnlyList<int> UpdatedItemIds);

public sealed record MissingFileConfirmedEvent(ReadingItemType ItemType, int ItemId, string FilePath, string Title);

public sealed record ReadingListChangedEvent(
    int ListId,
    string ListName,
    ReadingListChangeKind Kind,
    IReadOnlyList<int> AddedIssueIds,
    IReadOnlyList<int> RemovedIssueIds);

public sealed record SeriesStatusChangedEvent(int SeriesId, string SeriesName, SeriesStatus OldStatus, SeriesStatus NewStatus);

public enum CompletedCollectionKind
{
    Continuity,
    StoryEvent,
}

public sealed record CollectionCompletedEvent(CompletedCollectionKind Kind, int Id, string Name, int IssueCount, DateTime CompletedAtUtc);

public sealed record ScrapeCompletedEvent(IReadOnlyList<int> SeriesIds);

public enum ScheduledTaskOutcome
{
    Succeeded,
    Failed,
    Cancelled,
}

public sealed record ScheduledTaskRanEvent(string TaskId, string TaskName, DateTime StartedUtc, TimeSpan Duration, ScheduledTaskOutcome Outcome, string? Message);

public sealed class LibraryEvents
{
    public static LibraryEvents Default { get; } = new();

    public event Action<LibraryScanCompletedEvent>? LibraryScanCompleted;

    public event Action<MissingFileConfirmedEvent>? MissingFileConfirmed;

    public event Action<ReadingListChangedEvent>? ReadingListChanged;

    public event Action<string>? ManagerBypassed;

    public event Action<SeriesStatusChangedEvent>? SeriesStatusChanged;

    public event Action<CollectionCompletedEvent>? CollectionCompleted;

    public void Raise(SeriesStatusChangedEvent e) => Invoke(SeriesStatusChanged, e);

    public void Raise(CollectionCompletedEvent e) => Invoke(CollectionCompleted, e);

    public event Action<ScheduledTaskRanEvent>? ScheduledTaskRan;

    public void Raise(ScheduledTaskRanEvent e) => Invoke(ScheduledTaskRan, e);

    public event Action<ScrapeCompletedEvent>? ScrapeCompleted;

    public void Raise(ScrapeCompletedEvent e) => Invoke(ScrapeCompleted, e);

    public void Raise(LibraryScanCompletedEvent e) => Invoke(LibraryScanCompleted, e);

    public void Raise(MissingFileConfirmedEvent e) => Invoke(MissingFileConfirmed, e);

    public void Raise(ReadingListChangedEvent e) => Invoke(ReadingListChanged, e);

    public void RaiseManagerBypassed(string message) => Invoke(ManagerBypassed, message);

    private static void Invoke<T>(Action<T>? handlers, T payload)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<T>)handler)(payload);
            }
            catch (Exception)
            {
            }
        }
    }
}
