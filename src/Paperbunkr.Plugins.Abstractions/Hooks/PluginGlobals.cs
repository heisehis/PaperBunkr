using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;

namespace Paperbunkr.Plugins.Hooks;

public abstract class PluginGlobals
{
    public required IPluginEnvironment Environment { get; init; }

    public CancellationToken CancellationToken { get; set; }
}

public sealed class BooksHookGlobals : PluginGlobals
{
    public required IReadOnlyList<Issue> Books { get; init; }
}

public sealed class NovelBooksHookGlobals : PluginGlobals
{
    public required IReadOnlyList<Book> Books { get; init; }
}

public sealed class NewBooksHookGlobals : PluginGlobals
{
}

public sealed class CreateBookListHookGlobals : PluginGlobals
{
}

public sealed record PluginBookGroup(string Label, IReadOnlyList<Issue> Books, int? SuggestedKeepIssueId = null);

public sealed class ParseComicPathHookGlobals : PluginGlobals
{
    public required string Path { get; init; }
}

public sealed record ParsedComicPath(string? Series = null, string? Number = null, int? Volume = null, int? Year = null);

public sealed class NetSearchHookGlobals : PluginGlobals
{
    public required string Query { get; init; }
}

public sealed record NetSearchResult(string ExternalId, string Title, string? Url = null, double? Confidence = null);

public sealed class StartupHookGlobals : PluginGlobals
{
}

public sealed class ShutdownHookGlobals : PluginGlobals
{
}

public sealed class BookOpenedHookGlobals : PluginGlobals
{
    public required Issue Book { get; init; }
}

public sealed class ReaderResizedHookGlobals : PluginGlobals
{
    public required int Width { get; init; }
    public required int Height { get; init; }
}

public sealed class ConfigScriptHookGlobals : PluginGlobals
{
}

public sealed class ComicInfoHookGlobals : PluginGlobals
{
    public required Issue Book { get; init; }
}

public sealed class QuickOpenHookGlobals : PluginGlobals
{
    public required string Query { get; init; }
}

public sealed class DrawThumbnailOverlayHookGlobals : PluginGlobals
{
    public required Issue Book { get; init; }
}

public sealed class BookReadHookGlobals : PluginGlobals
{
    public required ReadingItemType ItemType { get; init; }
    public required int ItemId { get; init; }
    public int? SeriesId { get; init; }

    public int? PagesRead { get; init; }

    public required DateTime FinishedUtc { get; init; }
    public Issue? Issue { get; init; }
    public Book? Book { get; init; }
}

public sealed class LibraryScanCompletedHookGlobals : PluginGlobals
{
    public required IReadOnlyList<string> FolderPaths { get; init; }
    public required int AddedCount { get; init; }
    public required int UpdatedCount { get; init; }
    public required int SeriesTouched { get; init; }
    public required TimeSpan Duration { get; init; }
    public required IReadOnlyList<int> AddedItemIds { get; init; }
    public required IReadOnlyList<int> UpdatedItemIds { get; init; }
}

public sealed class MissingFileDetectedHookGlobals : PluginGlobals
{
    public required ReadingItemType ItemType { get; init; }
    public required int ItemId { get; init; }
    public required string FilePath { get; init; }
    public required string Title { get; init; }
}

public sealed class ContinuityCompletedHookGlobals : PluginGlobals
{
    public required CompletedCollectionKind Kind { get; init; }
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required int IssueCount { get; init; }
    public required DateTime CompletedAtUtc { get; init; }
}

public sealed class SeriesStatusChangedHookGlobals : PluginGlobals
{
    public required int SeriesId { get; init; }
    public required string SeriesName { get; init; }
    public required string? OldStatus { get; init; }
    public required string? NewStatus { get; init; }
}

public sealed class ScheduledTaskRanHookGlobals : PluginGlobals
{
    public required string TaskId { get; init; }
    public required string TaskName { get; init; }
    public required DateTime StartedUtc { get; init; }
    public required TimeSpan Duration { get; init; }
    public required string Outcome { get; init; }
    public required string? Message { get; init; }
}

public sealed class ReadingListChangedHookGlobals : PluginGlobals
{
    public required int ListId { get; init; }
    public required string ListName { get; init; }
    public required ReadingListChangeKind Kind { get; init; }
    public required IReadOnlyList<int> AddedIssueIds { get; init; }
    public required IReadOnlyList<int> RemovedIssueIds { get; init; }
}
