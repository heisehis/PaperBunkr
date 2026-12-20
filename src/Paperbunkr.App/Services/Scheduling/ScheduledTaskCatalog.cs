using System.Linq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Covers;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.Scheduling;

public static class ScheduledTaskCatalog
{
    public const string DbBackup = "db-backup";
    public const string LibraryScan = "library-scan";
    public const string BookScan = "book-scan";
    public const string SyncMetadata = "sync-metadata";
    public const string BookMetadataRefresh = "book-metadata-refresh";
    public const string ContentTypeSweep = "content-type-sweep";
    public const string ContentTypeTrackerClassify = "content-type-tracker-classify";
    public const string VerifyCovers = "verify-covers";
    public const string GenerateCovers = "generate-covers";
    public const string StoryEventAutodetect = "story-event-autodetect";
    public const string StoryEventIdentity = "story-event-identity";
    public const string FollowArcs = "follow-arcs";
    public const string ComicVineScrape = "comicvine-scrape";
    public const string ComicSeriesSummaryBackfill = "comic-series-summary-backfill";
    public const string ScrapeHealth = "scrape-health";
    public const string LibraryOrganize = "library-organize";
    public const string RemotePageCacheSweep = "remote-page-cache-sweep";
    public const string LibrarySnapshot = "library-snapshot";
    public const string GoalPaceCheck = "goal-pace-check";
    public const string DetectAdPages = "detect-ad-pages";
    public const string GcdMatch = "gcd-match";
    public const string MetronSync = "metron-sync";
    public const string VerseDbSync = "versedb-sync";
    public const string WeeklyReleases = "weekly-releases";
    public const string SynopsisGenreSuggest = "synopsis-genre-suggest";
    public const string FindRelatedSeries = "find-related-series";
    public const string EntityIndexRebuild = "entity-index-rebuild";
    public const string EntityImageFill = "entity-image-fill";

    public static IReadOnlyList<ScheduledTaskDescriptor> All { get; } = Build();

    private static IReadOnlyList<ScheduledTaskDescriptor> Build() => new[]
    {
        new ScheduledTaskDescriptor(
            DbBackup, "Back up database",
            "Copies the library database to your backup folder.",
            ActivityJobKind.Other, Priority: 1, SchedulerResourceClass.Db,
            TimeSpan.FromHours(4), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() =>
            {
                handle.Report("Backing up…");
                string path = new BackupService().BackupNow();
                return $"Backed up to {System.IO.Path.GetFileName(path)}";
            }, ct)),

        new ScheduledTaskDescriptor(
            EntityIndexRebuild, "Rebuild character and creator index",
            "Rebuilds the index behind character, team, location and creator pages from your issues' credits. Runs once; afterwards scans and edits keep it up to date.",
            ActivityJobKind.Other, Priority: 9, SchedulerResourceClass.Db,
            TimeSpan.FromDays(1), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                if (!EntityIndexSync.NeedsRebuild(context))
                {
                    return "Index is up to date";
                }

                EntityIndexSync.RebuildAll(context, new Progress<string>(detail => handle.Report(detail)), ct);
                return "Rebuilt the character and creator index";
            }, ct)),

        new ScheduledTaskDescriptor(
            EntityImageFill, "Fill character images",
            "Looks up images and short bios for characters, teams, creators and locations, 100 at a time, from Metron or ComicVine, and for manga creators from AniList or MangaDex. Only ones linked to those sites are looked up. Stays quiet when there is nothing left to look up.",
            ActivityJobKind.Other, Priority: 26, SchedulerResourceClass.Pictures,
            TimeSpan.FromMinutes(30), DefaultEnabled: true, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var result = await new EntityImageSweep(retryListPath: EntityImageRetryList.DefaultPath).RunAsync(new Progress<string>(detail => handle.Report(detail)), ct);
                return result.Describe();
            },
            UsesHeavyJobLane: false,
            FixedInterval: TimeSpan.FromMinutes(30),
            HasWork: EntityImageSweep.HasCandidates),

        new ScheduledTaskDescriptor(
            LibraryScan, "Scan comic library folders",
            "Looks for new or changed comics in your watched folders.",
            ActivityJobKind.LibraryScan, Priority: 2, SchedulerResourceClass.Db,
            TimeSpan.FromHours(6), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var result = await new LibraryFolderScanner().ScanAllAsync(Adapt(handle, "files"), ct);
                return result.IssuesAdded == 0
                    ? "No new comics found"
                    : $"Added {result.IssuesAdded} issue{Plural(result.IssuesAdded)} across {result.SeriesTouched} series";
            }),

        new ScheduledTaskDescriptor(
            BookScan, "Scan book folders",
            "Looks for new or changed books in your book folders.",
            ActivityJobKind.BookScan, Priority: 3, SchedulerResourceClass.Db,
            TimeSpan.FromHours(6), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var result = await new BookFolderScanService().ScanAllAsync(Adapt(handle, "files"), ct);
                return result.BooksAdded == 0
                    ? "No new books found"
                    : $"Added {result.BooksAdded} book{Plural(result.BooksAdded)} across {result.SeriesTouched} series";
            }),

        new ScheduledTaskDescriptor(
            BookMetadataRefresh, "Refresh book metadata from files",
            "Re-reads each book's file and fills blank publisher, language, ISBN, series, tags and rating. Never overwrites a value you set or cleared.",
            ActivityJobKind.SyncMetadata, Priority: 24, SchedulerResourceClass.Db,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var result = await new BookMetadataRefreshService().RunAsync(Adapt(handle, "books"), ct);
                return result.Describe();
            }),

        new ScheduledTaskDescriptor(
            SyncMetadata, "Re-read embedded metadata",
            "Re-reads ComicInfo.xml for linked issues and fills in blank fields.",
            ActivityJobKind.SyncMetadata, Priority: 4, SchedulerResourceClass.Db,
            TimeSpan.FromDays(7), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var result = await new LibraryFolderScanner().SyncMetadataAsync(Adapt(handle, "issues"), ct);
                return result.IssuesUpdated == 0
                    ? "No new metadata found"
                    : $"Updated {result.IssuesUpdated} issue{Plural(result.IssuesUpdated)}";
            }),

        new ScheduledTaskDescriptor(
            ContentTypeSweep, "Classify unknown series",
            "Assigns a content type (comic / manga / …) to series still marked unknown.",
            ActivityJobKind.Other, Priority: 5, SchedulerResourceClass.Db,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() =>
            {
                handle.Report("Classifying…");
                int changed = new LibraryFolderScanner().RunContentTypeSweepCore(ct);
                return changed == 0 ? "Nothing to classify" : $"Classified {changed} series";
            }, ct)),

        new ScheduledTaskDescriptor(
            ContentTypeTrackerClassify, "Classify series from trackers",
            "Looks unknown series up on MangaBaka, AniList and MangaDex to tell manga, manhwa and manhua apart. Confident matches are applied (with Undo); " +
            "the rest wait in Library Health > Review. Never changes a type you chose yourself.",
            ActivityJobKind.SyncMetadata, Priority: 20, SchedulerResourceClass.Network,
            TimeSpan.FromDays(1), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                handle.Report("Looking series up…");
                var result = await ContentTypeClassifierRunner.RunAsync(
                    ContentTypeClassifierRunner.ScheduledBudget,
                    (done, total) => handle.Report(done, total, $"{done} / {total} series"),
                    ct);
                string summary = ContentTypeClassifierRunner.Summarize(result);
                handle.Succeed(summary, result.Queued > 0 ? new ActivityLink(ActivityLinkKind.Preferences, "LibraryHealth") : null);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            VerifyCovers, "Verify cover thumbnails",
            "Re-generates covers whose source file has changed since the thumbnail was made.",
            ActivityJobKind.GenerateCovers, Priority: 6, SchedulerResourceClass.DiskCpu,
            TimeSpan.FromDays(14), DefaultEnabled: true, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                await new CoverThumbnailService().VerifyAllAsync(Adapt(handle, "comics"), ct);
                await new BookCoverThumbnailService().VerifyAllAsync(Adapt(handle, "books"), ct);
                MarkCoverVerificationDone();
                return "Covers verified";
            }),

        new ScheduledTaskDescriptor(
            GenerateCovers, "Generate missing covers",
            "Creates cover thumbnails for comics that don't have one yet.",
            ActivityJobKind.GenerateCovers, Priority: 7, SchedulerResourceClass.DiskCpu,
            TimeSpan.FromDays(7), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                await new CoverThumbnailService().GenerateAllAsync(Adapt(handle, "issues"), ct);
                return "Covers generated";
            }),

        new ScheduledTaskDescriptor(
            StoryEventAutodetect, "Find story-event suggestions",
            "Groups already-tagged Story Arc issues into story-event suggestions, optionally " +
            "verified against ComicVine/Metron if configured in Preferences > Libraries.",
            ActivityJobKind.SyncMetadata, Priority: 8, SchedulerResourceClass.Network,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                handle.Report("Grouping story arcs…");
                using var context = PaperbunkrDb.CreateContext();
                var candidates = StoryArcGroupingResolver.GetCandidates(context);
                handle.Report("Verifying against ComicVine/Metron…");
                var verified = await ArcExternalVerificationService.VerifyAsync(context, candidates, ct);

                string summary = verified.Count == 0
                    ? "No new story-event suggestions found"
                    : $"{verified.Count} new story-event suggestion{Plural(verified.Count)} found";

                var link = verified.Count > 0 ? new ActivityLink(ActivityLinkKind.StoryEventsScreen) : null;
                handle.Succeed(summary, link);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            StoryEventIdentity, "Check story events",
            "Looks up each story event's ComicVine and Metron arc ids, merges events that turn out to be the same arc (the two sites " +
            "often spell one arc differently), then works out which events come before which (prequels, sequels, continuations) " +
            "from your library, Comic Book Reading Orders and Metron's reading lists. Unsure matches wait under Possible duplicates on the Continuity screen.",
            ActivityJobKind.SyncMetadata, Priority: 17, SchedulerResourceClass.Network,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                string summary = await StoryEventChecks.RunAsync(
                    new Progress<(int Done, int Total)>(p => handle.Report(p.Done, p.Total, "Checking story events")), ct);
                handle.Succeed(summary, new ActivityLink(ActivityLinkKind.StoryEventsScreen));
                return summary;
            }),

        new ScheduledTaskDescriptor(
            FollowArcs, "Follow story arcs",
            "Refreshes the story-arc reading lists you follow and requests any newly listed issues you don't have. " +
            "Needs Acquisition switched on and your ComicVine key.",
            ActivityJobKind.Acquisition, Priority: 10, SchedulerResourceClass.Network,
            TimeSpan.FromDays(1), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                using var context = PaperbunkrDb.CreateContext();
                if (!context.GetOrCreateAcquisitionSettings().Enabled)
                {
                    const string off = "Acquisition is switched off, so nothing was requested.";
                    handle.Succeed(off);
                    return off;
                }

                handle.Report("Refreshing followed arcs…");
                var key = Paperbunkr.Data.Credentials.CredentialStore.Get(context, "ComicVine", Paperbunkr.Data.Entities.CredentialKind.ApiKey);
                var comicVine = string.IsNullOrWhiteSpace(key)
                    ? null
                    : new Paperbunkr.Data.ComicVine.ComicVineClient(key, Paperbunkr.Data.ComicVine.ComicVineRequestPriority.Low);

                var metron = Paperbunkr.Data.ComicVine.ComicProviderFactory.Create(context, Paperbunkr.Data.Entities.ComicProvider.Metron, Paperbunkr.Data.ComicVine.ComicVineRequestPriority.Low);
                var result = await Paperbunkr.Data.Acquisition.ArcFollowService.RunAsync(context, comicVine, ct, progress: (done, total) => handle.Report(done, total, $"{done} / {total} arcs"),
                    clientFor: comicVine is null && metron is null ? null : provider => provider == Paperbunkr.Data.Entities.ComicProvider.Metron ? metron : comicVine);

                var parts = new System.Collections.Generic.List<string> { $"{result.ListsChecked} arc{Plural(result.ListsChecked)} checked" };
                if (result.IssuesAdded > 0) parts.Add($"{result.IssuesAdded} new entr{(result.IssuesAdded == 1 ? "y" : "ies")}");
                if (result.Requested > 0) parts.Add($"{result.Requested} requested");
                if (result.Unresolved > 0) parts.Add($"{result.Unresolved} couldn't be matched");
                if (comicVine is null && result.ListsChecked > 0) parts.Add("add a ComicVine key to request missing issues");
                if (result.Problems.Count > 0) parts.Add($"{result.Problems.Count} problem{Plural(result.Problems.Count)}: {result.Problems[0]}");

                string summary = string.Join(", ", parts) + ".";
                handle.Succeed(summary, result.Requested > 0 ? new ActivityLink(ActivityLinkKind.WantedScreen) : null);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            ComicVineScrape, "Scrape unscraped comics",
            "Matches comics that have no details yet (from the source chosen under Organize & scrape, Metron by default), without asking. Comics that need a choice wait in the review list " +
            "(Preferences → Organize & scrape). Needs a Metron token or a ComicVine key.",
            ActivityJobKind.Scrape, Priority: 11, SchedulerResourceClass.Network,
            TimeSpan.FromDays(1), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var scraper = Paperbunkr.App.Scraper.ScheduledCoordinators.Scraper;
                if (scraper is null)
                {
                    const string notReady = "The scraper isn't ready yet.";
                    handle.Succeed(notReady);
                    return notReady;
                }

                handle.Report("Scraping unscraped comics…");
                string summary = await scraper.ScrapeUnscrapedAsync(ct, handle);
                handle.Succeed(summary);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            ScrapeHealth, "Scrape health check",
            "Tries the comics waiting for review again (sources add and fix records over time) and removes leftover copies an interrupted write or organize left beside comics. Never asks; what still can't be matched stays in the review list.",
            ActivityJobKind.Scrape, Priority: 23, SchedulerResourceClass.Network,
            TimeSpan.FromDays(1), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var scraper = Paperbunkr.App.Scraper.ScheduledCoordinators.Scraper;
                if (scraper is null)
                {
                    const string notReady = "The scraper isn't ready yet.";
                    handle.Succeed(notReady);
                    return notReady;
                }

                handle.Report("Checking scraped comics…");
                string summary = await scraper.RunHealthPassAsync(ct, handle);
                handle.Succeed(summary);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            ComicSeriesSummaryBackfill, "Fill missing comic series summaries",
            "Fetches series descriptions for comics already linked to Metron or ComicVine. Fills blank summaries only; unlinked series and sources without a description are reported, not guessed.",
            ActivityJobKind.SyncMetadata, Priority: 22, SchedulerResourceClass.Network,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                using var context = PaperbunkrDb.CreateContext();
                var result = await Paperbunkr.Data.ComicVine.ComicSeriesSummaryBackfill.RunAsync(
                    PaperbunkrDb.CreateContext,
                    provider => Paperbunkr.Data.ComicVine.ComicProviderFactory.Create(
                        context, provider, Paperbunkr.Data.ComicVine.ComicVineRequestPriority.Low),
                    (done, total) => handle.Report(done, total, $"Checked {done} of {total} series"), ct);
                string summary = result.Describe();
                handle.Succeed(summary);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            LibraryOrganize, "Organize library",
            "Moves or copies files into the folders an organizer profile's templates describe. Uses the profile marked for scheduled runs " +
            "(Preferences → Organize & scrape); nothing happens until one is. Every move can be undone.",
            ActivityJobKind.Import, Priority: 12, SchedulerResourceClass.Db,
            TimeSpan.FromDays(1), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var organizer = Paperbunkr.App.Scraper.ScheduledCoordinators.Organizer;
                if (organizer is null)
                {
                    const string notReady = "The organizer isn't ready yet.";
                    handle.Succeed(notReady);
                    return notReady;
                }

                var scheduled = organizer.Profiles.GetAll().Where(p => p.UseForScheduledRun).ToList();
                if (scheduled.Count == 0)
                {
                    const string none = "No organizer profile is marked for scheduled runs, so nothing was organized.";
                    handle.Succeed(none);
                    return none;
                }

                handle.Report(scheduled.Count == 1 ? $"Organizing with \"{scheduled[0].Name}\"…" : $"Organizing with {scheduled.Count} profiles…");
                string summary = await organizer.OrganizeLibraryAsync(scheduled.Select(p => p.Id).ToList(), ct, handle);
                handle.Succeed(summary);
                return summary;
            }),

        new ScheduledTaskDescriptor(
            RemotePageCacheSweep, "Clean up remote library pages",
            "Removes pages of remote libraries you haven't opened in 30 days from this computer. They are downloaded again if you open them.",
            ActivityJobKind.Other, Priority: 13, SchedulerResourceClass.DiskCpu,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() =>
            {
                handle.Report("Checking cached pages…");
                int removed = Paperbunkr.App.Services.Sharing.PeerPageCache.Shared.SweepExpired();
                return removed == 0 ? "Nothing to clean up" : $"Removed {removed} page{Plural(removed)}";
            }, ct)),

        new ScheduledTaskDescriptor(
            LibrarySnapshot, "Record daily library snapshot",
            "Counts your unread comics for the Backlog burn-down chart on the Insights screen.",
            ActivityJobKind.Other, Priority: 14, SchedulerResourceClass.Db,
            TimeSpan.FromHours(24), DefaultEnabled: true, ScheduleMode.DailyAt,
            static (handle, ct) => Task.Run(() =>
            {
                handle.Report("Recording snapshot…");
                using var context = PaperbunkrDb.CreateContext();
                var (total, backlog) = new LibrarySnapshotService().Capture(context);
                return backlog == 0 ? "No backlog - all caught up" : $"{backlog} of {total} comics unread";
            }, ct)),

        new ScheduledTaskDescriptor(
            GoalPaceCheck, "Check reading goal pace",
            "Lets you know if you're falling behind on an active reading goal.",
            ActivityJobKind.Other, Priority: 15, SchedulerResourceClass.Db,
            TimeSpan.FromHours(24), DefaultEnabled: true, ScheduleMode.DailyAt,
            static (handle, ct) => Task.Run(() =>
            {
                handle.Report("Checking goal pace…");
                using var context = PaperbunkrDb.CreateContext();
                int behind = GoalResolver.Build(context, DateTime.UtcNow).Count(g => g.PaceState == GoalPaceState.Behind);
                return behind == 0 ? "No goals behind pace" : $"{behind} goal{Plural(behind)} behind pace";
            }, ct)),

        new ScheduledTaskDescriptor(
            DetectAdPages, "Detect advertisement pages",
            "Looks for pages that match ads you have already tagged in the reader and lists them in Library Health.",
            ActivityJobKind.Other, Priority: 16, SchedulerResourceClass.DiskCpu,
            TimeSpan.FromDays(7), DefaultEnabled: false, ScheduleMode.Interval,
            static async (handle, ct) =>
            {
                var result = await new Paperbunkr.App.Services.AdDetection.AdPageDetectionService().ScanAsync(Adapt(handle, "issues"), ct);
                if (result.IssuesScanned == 0 && result.IssuesFailed == 0)
                {
                    return "Nothing to scan yet - tag an advertisement page in the reader first";
                }

                return result.ProposalsCreated == 0
                    ? "No new ad pages found"
                    : $"Found {result.ProposalsCreated} possible ad page{Plural(result.ProposalsCreated)} - review them in Library Health";
            }),

        new ScheduledTaskDescriptor(
            GcdMatch, "Match series to GCD",
            "Links your series and issues to the Grand Comics Database data (downloaded under Preferences → Connections) so continued " +
            "series are linked and story events are ordered by on-sale dates. Uses Metron's GCD ids when Metron is connected.",
            ActivityJobKind.SyncMetadata, Priority: 18, SchedulerResourceClass.Network,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() => Paperbunkr.App.Services.Gcd.GcdMatching.RunAsync(() => PaperbunkrDb.CreateContext(), handle, ct), ct)),

        new ScheduledTaskDescriptor(
            FindRelatedSeries, "Find related series",
            "Links later volumes, annuals and specials, team-up titles and story-event tie-ins on each series' Related tab, and asks Metron " +
            "which series go together when Metron is connected. Relations you made yourself are never changed, and ones you remove stay removed.",
            ActivityJobKind.SyncMetadata, Priority: 25, SchedulerResourceClass.Network,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => SeriesConnectorRunner.RunFullAsync(() => PaperbunkrDb.CreateContext(), handle, ct),
            UsesHeavyJobLane: false),

        new ScheduledTaskDescriptor(
            MetronSync, "Sync with Metron",
            "Keeps your Metron account's pull list, collection, read dates and wish list in step with this library. " +
            "Turned on and off by the account sync switch under Preferences → Connections.",
            ActivityJobKind.SyncMetadata, Priority: 19, SchedulerResourceClass.Network,
            TimeSpan.FromHours(1), DefaultEnabled: false, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() => MetronAccountSyncRunner.RunScheduledAsync(() => PaperbunkrDb.CreateContext(), handle, ct), ct),
            UsesHeavyJobLane: false),

        new ScheduledTaskDescriptor(
            VerseDbSync, "Sync with VerseDB",
            "Sends the reads, ratings, owned comics and wanted issues switched on under Preferences → Connections to your VerseDB account, within VerseDB's hourly write limit. " +
            "Nothing is ever deleted on VerseDB.",
            ActivityJobKind.SyncMetadata, Priority: 28, SchedulerResourceClass.Network,
            TimeSpan.FromHours(1), DefaultEnabled: false, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() => VerseDbAccountSyncRunner.RunScheduledAsync(() => PaperbunkrDb.CreateContext(), handle, ct), ct),
            UsesHeavyJobLane: false),

        new ScheduledTaskDescriptor(
            WeeklyReleases, "Fetch weekly releases",
            "Fetches last week's, this week's and the next four weeks' new comics from Metron (or ComicVine when Metron is not connected) for Wanted → Releases, " +
            "and adds new issues of series you follow to the Wanted queue. Needs only your Metron login; searching for downloads is separate, under Acquisition.",
            ActivityJobKind.Acquisition, Priority: 27, SchedulerResourceClass.Network,
            TimeSpan.FromDays(7), DefaultEnabled: true, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() => WeeklyReleasesTask.RunAsync(
                PaperbunkrDb.CreateContext,
                context => Paperbunkr.Data.Acquisition.PullListSourceFactory.Create(context, Paperbunkr.Data.ComicVine.ComicVineRequestPriority.Low),
                handle, DateTime.UtcNow.Date, ct,
                Paperbunkr.Data.Acquisition.PullListSourceFactory.CreateSecondary), ct),
            UsesHeavyJobLane: false),

        new ScheduledTaskDescriptor(
            SynopsisGenreSuggest, "Suggest genres from synopses",
            "Reads the synopsis of series that have no genre and suggests one when the wording is clear enough. " +
            "Suggestions wait in Library Health > Review > Metadata Proposals; nothing is changed until you accept one.",
            ActivityJobKind.SyncMetadata, Priority: 21, SchedulerResourceClass.Db,
            TimeSpan.FromDays(1), DefaultEnabled: false, ScheduleMode.Interval,
            static (handle, ct) => Task.Run(() =>
            {
                handle.Report("Reading synopses…");
                using var context = PaperbunkrDb.CreateContext();
                var result = SynopsisGenreInferrer.SuggestForLibrary(context);
                handle.Succeed(result.Summary, result.Suggested > 0 ? new ActivityLink(ActivityLinkKind.Preferences, "LibraryHealth/Review/Proposals") : null);
                return result.Summary;
            }, ct)),
    };

    public static ScheduledTaskDescriptor? Find(string id)
    {
        foreach (var d in All)
        {
            if (d.Id == id)
            {
                return d;
            }
        }

        return null;
    }

    private static IProgress<(int Done, int Total)> Adapt(IActivityJobHandle handle, string unit) =>
        new Progress<(int Done, int Total)>(p => handle.Report(p.Done, p.Total, $"{p.Done} / {p.Total} {unit}"));

    private static string Plural(int n) => n == 1 ? string.Empty : "s";

    private static void MarkCoverVerificationDone()
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            context.GetOrCreateAppSettings().LastCoverVerificationUtc = DateTime.UtcNow;
            context.SaveChanges();
        }
        catch
        {
        }
    }
}
