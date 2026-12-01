namespace Paperbunkr.Plugins.Hooks;

public static class PluginHooks
{
    public const string CreateBookList = "CreateBookList";
    public const string ParseComicPath = "ParseComicPath";
    public const string Library = "Library";
    public const string Editor = "Editor";
    public const string Books = "Books";
    public const string NewBooks = "NewBooks";
    public const string BookOpened = "BookOpened";
    public const string ReaderResized = "ReaderResized";
    public const string NetSearch = "NetSearch";
    public const string Startup = "Startup";
    public const string Shutdown = "Shutdown";
    public const string ConfigScript = "ConfigScript";
    public const string ComicInfoHtml = "ComicInfoHtml";
    public const string ComicInfoUI = "ComicInfoUI";
    public const string QuickOpenHtml = "QuickOpenHtml";
    public const string QuickOpenUI = "QuickOpenUI";
    public const string DrawThumbnailOverlay = "DrawThumbnailOverlay";

    public const string BookRead = "BookRead";

    public const string LibraryScanCompleted = "LibraryScanCompleted";

    public const string MissingFileDetected = "MissingFileDetected";

    public const string ReadingListChanged = "ReadingListChanged";

    public const string ContinuityCompleted = "ContinuityCompleted";

    public const string SeriesStatusChanged = "SeriesStatusChanged";

    public const string ScheduledTaskRan = "ScheduledTaskRan";

    public static readonly IReadOnlyList<string> DomainEventHooks = new[] { BookRead, LibraryScanCompleted, MissingFileDetected, ReadingListChanged, ContinuityCompleted, SeriesStatusChanged, ScheduledTaskRan };

    private const string DescBookRead = "Actions when a Book is finished";
    private const string DescLibraryScan = "Actions when a Library scan completes";
    private const string DescMissingFile = "Actions when a file is confirmed missing";
    private const string DescReadingList = "Actions when a Reading List changes";
    private const string DescContinuityCompleted = "Actions when a Continuity or Story Event is finished";
    private const string DescSeriesStatus = "Actions when a Series' status changes";
    private const string DescScheduledTask = "Actions when a scheduled task runs";

    private const string DescEditBooks = "Edit/Update Books Commands";
    private const string DescNewBooks = "Create New Books Commands";
    private const string DescParsePath = "Book Path Parsers";
    private const string DescBookOpened = "Actions when Books are opened";
    private const string DescReaderResized = "Actions when Reader is resized";
    private const string DescSearch = "Additional Search Providers";
    private const string DescInfo = "Book Information Panels";
    private const string DescStartup = "Actions when Paperbunkr starts";
    private const string DescShutdown = "Actions when Paperbunkr shuts down";
    private const string DescQuickOpen = "Quick Open Panels";
    private const string DescThumbOverlay = "Custom Book Thumbnail Overlays";

    public static readonly IReadOnlyDictionary<string, string> ValidHooks = new Dictionary<string, string>
    {
        [CreateBookList] = DescEditBooks,
        [ParseComicPath] = DescParsePath,
        [Library] = DescEditBooks,
        [Editor] = DescEditBooks,
        [Books] = DescEditBooks,
        [NewBooks] = DescNewBooks,
        [BookOpened] = DescBookOpened,
        [ReaderResized] = DescReaderResized,
        [NetSearch] = DescSearch,
        [Startup] = DescStartup,
        [Shutdown] = DescShutdown,
        [ConfigScript] = string.Empty,
        [ComicInfoHtml] = DescInfo,
        [ComicInfoUI] = DescInfo,
        [QuickOpenHtml] = DescQuickOpen,
        [QuickOpenUI] = DescQuickOpen,
        [DrawThumbnailOverlay] = DescThumbOverlay,
        [BookRead] = DescBookRead,
        [LibraryScanCompleted] = DescLibraryScan,
        [MissingFileDetected] = DescMissingFile,
        [ReadingListChanged] = DescReadingList,
        [ContinuityCompleted] = DescContinuityCompleted,
        [SeriesStatusChanged] = DescSeriesStatus,
        [ScheduledTaskRan] = DescScheduledTask,
    };

    private static readonly IReadOnlyDictionary<string, Version> HookSince = ValidHooks.Keys
        .ToDictionary(hook => hook, hook => hook switch
        {
            SeriesStatusChanged or ScheduledTaskRan => new Version(4, 5),
            ContinuityCompleted => new Version(4, 4),
            _ => DomainEventHooks.Contains(hook) ? new Version(4, 1) : new Version(4, 0),
        });

    public static Version? Since(string hook) => HookSince.GetValueOrDefault(hook);
}
