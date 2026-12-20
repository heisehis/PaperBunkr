using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using cYo.Projects.ComicRack.Engine;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using Paperbunkr.App.Plugins;
using Paperbunkr.Data;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.Services;

public sealed class LibraryScanPresenceSnapshot
{
    private readonly HashSet<string> _observedComicPaths;
    private readonly HashSet<string> _supportedExtensions;
    private readonly string[] _completedRoots;

    internal LibraryScanPresenceSnapshot(
        IEnumerable<string> observedComicPaths,
        IEnumerable<string> supportedExtensions,
        IEnumerable<string> completedRoots)
    {
        _observedComicPaths = new HashSet<string>(observedComicPaths, StringComparer.OrdinalIgnoreCase);
        _supportedExtensions = new HashSet<string>(supportedExtensions, StringComparer.OrdinalIgnoreCase);
        _completedRoots = completedRoots.ToArray();
    }

    public bool TryGetExists(string? path, out bool exists)
    {
        exists = false;
        if (!TryCanonicalize(path, out string canonicalPath)
            || !_supportedExtensions.Contains(Path.GetExtension(canonicalPath)))
        {
            return false;
        }

        foreach (string root in _completedRoots)
        {
            if (IsWithinRoot(root, canonicalPath))
            {
                exists = _observedComicPaths.Contains(canonicalPath);
                return true;
            }
        }

        return false;
    }

    internal static bool TryCanonicalize(string? path, out string canonicalPath)
    {
        canonicalPath = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            canonicalPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static bool IsWithinRoot(string root, string path)
    {
        try
        {
            string relative = Path.GetRelativePath(root, path);
            return !Path.IsPathRooted(relative)
                && !relative.Equals("..", StringComparison.Ordinal)
                && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}

public record LibraryFolderScanResult(int IssuesAdded, int SeriesTouched, IReadOnlyList<int> AddedIssueIds)
{
    public LibraryFolderScanDiagnostics? Diagnostics { get; init; }

    public LibraryScanPresenceSnapshot? PresenceSnapshot { get; init; }
}

public sealed record LibraryFolderScanDiagnostics(
    int AvailableWatchedFolders,
    long FilePathsEnumerated,
    long SupportedComicFiles,
    long AlreadyTrackedPaths,
    long CandidateFiles,
    int IssuesImported,
    TimeSpan EnumerationAndFiltering,
    TimeSpan ImportProcessing,
    TimeSpan TotalScan);

public record LibraryMetadataSyncResult(int IssuesUpdated);

public record LibrarySeriesResyncResult(int IssuesReassigned);

public class LibraryFolderScanner
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public static PluginHostService? PluginHost { get; set; }

    public static PluginScanAlertService? ScanAlertService { get; set; }

    public static Action<Paperbunkr.Data.ReadingLists.Matching.HealResult>? ReadingListsHealed { get; set; }

    private void HealReadingLists(IReadOnlyCollection<int> addedIssueIds)
    {
        if (addedIssueIds.Count == 0)
        {
            return;
        }

        try
        {
            using var context = _contextFactory();
            var healed = Paperbunkr.Data.ReadingLists.Matching.ReadingListHealer.RecheckFor(context, addedIssueIds);
            if (healed.Relinked > 0 || healed.NeedChoice > 0 || healed.StillMissing > 0 || healed.AlreadyInList.Count > 0)
            {
                ReadingListsHealed?.Invoke(healed);
            }
        }
        catch (Exception ex) when (ex is DbUpdateException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
        }
    }

    public LibraryFolderScanner()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal LibraryFolderScanner(Func<PaperbunkrDbContext> contextFactory, LibraryEvents? events = null)
    {
        _contextFactory = contextFactory;
        _events = events ?? LibraryEvents.Default;
    }

    private readonly LibraryEvents _events;

    public async Task<LibraryFolderScanResult> ScanAllAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(() => ScanAll(progress, ct), ct);
    }

    private LibraryFolderScanResult ScanAll(IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        using var context = _contextFactory();
        var totalTimer = System.Diagnostics.Stopwatch.StartNew();
        var enumerationTimer = System.Diagnostics.Stopwatch.StartNew();

        var supportedExtensions = new HashSet<string>(Providers.Readers.GetFileExtensions(), StringComparer.OrdinalIgnoreCase);
        var existingPaths = new HashSet<string>(
            context.Issues.Where(i => i.FilePath != null).Select(i => i.FilePath!),
            StringComparer.OrdinalIgnoreCase);

        var candidateFiles = new List<string>();
        var scannedFolders = new List<string>();
        var canonicalScannedRoots = new List<string>();
        var observedComicPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int availableWatchedFolders = 0;
        long filePathsEnumerated = 0;
        long supportedComicFiles = 0;
        long alreadyTrackedPaths = 0;
        foreach (string folder in context.WatchedFolders.Select(w => w.Path).ToList())
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            availableWatchedFolders++;
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                filePathsEnumerated++;
                bool supportedComic = supportedExtensions.Contains(Path.GetExtension(file));
                if (supportedComic && LibraryScanPresenceSnapshot.TryCanonicalize(file, out string canonicalFile))
                {
                    observedComicPaths.Add(canonicalFile);
                }

                if (!supportedComic)
                {
                    continue;
                }

                supportedComicFiles++;
                if (existingPaths.Contains(file))
                {
                    alreadyTrackedPaths++;
                    continue;
                }

                candidateFiles.Add(file);
            }

            scannedFolders.Add(folder);
            if (LibraryScanPresenceSnapshot.TryCanonicalize(folder, out string canonicalRoot))
            {
                canonicalScannedRoots.Add(canonicalRoot);
            }
        }

        enumerationTimer.Stop();
        var importTimer = System.Diagnostics.Stopwatch.StartNew();
        var imported = ImportFiles(context, candidateFiles, progress, ct);
        importTimer.Stop();
        BackfillPageCounts(context, progress, ct);
        totalTimer.Stop();
        var result = imported with
        {
            PresenceSnapshot = new LibraryScanPresenceSnapshot(observedComicPaths, supportedExtensions, canonicalScannedRoots),
            Diagnostics = new LibraryFolderScanDiagnostics(
                availableWatchedFolders,
                filePathsEnumerated,
                supportedComicFiles,
                alreadyTrackedPaths,
                candidateFiles.Count,
                imported.IssuesAdded,
                enumerationTimer.Elapsed,
                importTimer.Elapsed,
                totalTimer.Elapsed),
        };

        _events.Raise(new LibraryScanCompletedEvent(
            scannedFolders,
            result.IssuesAdded,
            UpdatedCount: 0,
            result.SeriesTouched,
            totalTimer.Elapsed,
            result.AddedIssueIds,
            Array.Empty<int>()));

        return result;
    }

    private static void FillPageCount(Issue issue, string file)
    {
        int counted = ArchivePageCounter.Count(file);
        if (counted > 0)
        {
            issue.PageCount = counted;
        }
    }

    private static void BackfillPageCounts(PaperbunkrDbContext context, IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        var uncounted = context.Issues
            .Where(i => i.FilePath != null && (i.PageCount == null || i.PageCount <= 0))
            .ToList()
            .Where(i => File.Exists(i.FilePath))
            .ToList();
        int done = 0;
        foreach (var issue in uncounted)
        {
            ct.ThrowIfCancellationRequested();
            FillPageCount(issue, issue.FilePath!);
            done++;
            if (done % 50 == 0 || done == uncounted.Count)
            {
                context.SaveChanges();
            }

            progress.Report((done, uncounted.Count));
        }
    }

    private static readonly SemaphoreSlim NewFileImports = new(1, 1);

    public bool TrustEmbeddedSeries { get; init; }

    public async Task<LibraryFolderScanResult> ImportNewFilesAsync(IReadOnlyCollection<string> files, IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        await NewFileImports.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await ImportNewFilesCoreAsync(files, progress, ct).ConfigureAwait(false);
        }
        finally
        {
            NewFileImports.Release();
        }
    }

    private async Task<LibraryFolderScanResult> ImportNewFilesCoreAsync(IReadOnlyCollection<string> files, IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        return await Task.Run(
            () =>
            {
                using var context = _contextFactory();

                var supportedExtensions = new HashSet<string>(Providers.Readers.GetFileExtensions(), StringComparer.OrdinalIgnoreCase);
                var existingPaths = new HashSet<string>(
                    context.Issues.Where(i => i.FilePath != null).Select(i => i.FilePath!),
                    StringComparer.OrdinalIgnoreCase);

                var candidateFiles = files
                    .Where(f => supportedExtensions.Contains(Path.GetExtension(f)) && !existingPaths.Contains(f))
                    .ToList();

                return ImportFiles(context, candidateFiles, progress, ct);
            },
            ct).ConfigureAwait(false);
    }

    private LibraryFolderScanResult ImportFiles(PaperbunkrDbContext context, List<string> candidateFiles, IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        int total = candidateFiles.Count;
        int done = 0;
        progress.Report((0, total));

        var appSettings = context.GetOrCreateAppSettings();

        bool honourAllRemoved = appSettings.DontReimportRemovedFiles;
        var removedPaths = new HashSet<string>(
            context.RemovedFilePaths.Where(r => honourAllRemoved || r.KeepFile).Select(r => r.FilePath),
            StringComparer.OrdinalIgnoreCase);

        var seriesByName = new Dictionary<string, Series>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in context.Series.OrderBy(s => s.Id).ToList())
        {
            seriesByName.TryAdd(existing.Name, existing);
        }


        var seriesTouched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var addedIssues = new List<Issue>();
        var mangaInheritance = new Dictionary<int, Paperbunkr.Data.Metadata.Manga.MangaSeriesInheritance?>();
        var embeddedMetronIds = new List<(Issue Issue, EmbeddedMetronIds Ids)>();
        int issuesAdded = 0;

        var autoAcceptedSeriesProposals = new List<MetadataProposal>();

        foreach (string file in candidateFiles)
        {
            ct.ThrowIfCancellationRequested();

            if (removedPaths?.Contains(file) == true)
            {
                progress.Report((++done, total));
                continue;
            }

            try
            {
                var nameInfo = ComicNameInfo.FromFilePath(file);
                ApplyParseComicPathOverride(nameInfo, file);
                var embeddedInfo = EmbeddedComicInfoReader.TryRead(file);

                string? embeddedSeriesName = string.IsNullOrWhiteSpace(embeddedInfo?.Series) ? null : embeddedInfo.Series.Trim();
                string? filenameSeriesName = string.IsNullOrWhiteSpace(nameInfo.Series) ? null : nameInfo.Series.Trim();
                bool seriesMismatch = embeddedSeriesName is not null && filenameSeriesName is not null
                    && !string.Equals(embeddedSeriesName, filenameSeriesName, StringComparison.OrdinalIgnoreCase);
                bool autoAcceptSeriesProposal = seriesMismatch && !TrustEmbeddedSeries && MetadataAutoApply.ShouldApply(appSettings, FilenameConfidence);

                string seriesName = embeddedSeriesName ?? filenameSeriesName ?? "Unknown";

                bool isNewSeries = !seriesByName.TryGetValue(seriesName, out var series);
                if (isNewSeries)
                {
                    foreach (var candidate in seriesByName)
                    {
                        if (TitleNormalizer.NamesMatch(candidate.Key, seriesName))
                        {
                            series = candidate.Value;
                            isNewSeries = false;
                            break;
                        }
                    }
                }

                if (isNewSeries)
                {
                    if (IsTradePaperback(embeddedInfo?.Format))
                    {
                        string stripped = StripCollectionWording(seriesName);
                        if (!string.Equals(stripped, seriesName, StringComparison.OrdinalIgnoreCase)
                            && seriesByName.TryGetValue(stripped, out var folded))
                        {
                            series = folded;
                            isNewSeries = false;
                        }
                    }
                }

                if (isNewSeries)
                {
                    series = new Series { Name = seriesName };
                    context.Series.Add(series);
                    seriesByName[seriesName] = series;
                }

                series = series ?? throw new InvalidOperationException("Series resolution did not produce a series.");

                var issue = new Issue
                {
                    Series = series,
                    FilePath = file,
                    AddedTime = DateTime.UtcNow,
                };
                Paperbunkr.Data.Library.IssueFileStats.TryApply(issue);

                if (embeddedInfo is not null)
                {
                    CeLibraryMigrator.MapStoryFields(embeddedInfo, issue);
                    ImportPageSpreadPositions(context, issue, embeddedInfo);

                    if (isNewSeries && embeddedInfo.Manga != MangaYesNo.Unknown)
                    {
                        var (contentType, readingMode) = CeLibraryMigrator.MapMangaField(embeddedInfo.Manga);
                        series.ContentType = contentType;
                        series.ReadingMode = readingMode;
                        series.ContentTypeSource = ContentTypeSource.Embedded;
                    }
                    else if (isNewSeries && PublisherContentTypeClassifier.TryClassify(issue.Publisher, out var publisherContentType, out var publisherReadingMode))
                    {
                        series.ContentType = publisherContentType;
                        series.ReadingMode = publisherReadingMode;
                        series.ContentTypeSource = ContentTypeSource.Publisher;
                    }
                    else if (isNewSeries && LanguageIsoClassifier.TryClassify(issue.LanguageISO, out var languageContentType, out var languageReadingMode))
                    {
                        series.ContentType = languageContentType;
                        series.ReadingMode = languageReadingMode;
                        series.ContentTypeSource = ContentTypeSource.Language;
                    }
                }

                EmbeddedSidecarReader.TryRead(file)?.ApplyTo(issue);

                if (issue.Number is null && !string.IsNullOrWhiteSpace(nameInfo.Number))
                {
                    AddFilenameProposal(context, issue, MetadataProposalField.Number, nameInfo.Number, appSettings);
                }

                if (issue.Volume is null && nameInfo.Volume > 0)
                {
                    AddFilenameProposal(context, issue, MetadataProposalField.Volume, nameInfo.Volume.ToString(), appSettings);
                }

                if (issue.Year is null && nameInfo.Year > 0)
                {
                    AddFilenameProposal(context, issue, MetadataProposalField.Year, nameInfo.Year.ToString(), appSettings);
                }

                if (seriesMismatch)
                {
                    var now = DateTime.UtcNow;
                    var seriesProposal = new MetadataProposal
                    {
                        Issue = issue,
                        Field = MetadataProposalField.Series,
                        CurrentValue = embeddedSeriesName,
                        ProposedValue = filenameSeriesName,
                        Source = MetadataProposalSource.FilenameParser,
                        Confidence = FilenameConfidence,
                        Status = autoAcceptSeriesProposal ? MetadataProposalStatus.Accepted : MetadataProposalStatus.Pending,
                        CreatedAt = now,
                        ResolvedAt = autoAcceptSeriesProposal ? now : null,
                    };
                    issue.MetadataProposals.Add(seriesProposal);
                    context.MetadataProposals.Add(seriesProposal);

                    if (autoAcceptSeriesProposal)
                    {
                        autoAcceptedSeriesProposals.Add(seriesProposal);
                    }
                }

                if (series.Id != 0)
                {
                    if (!mangaInheritance.TryGetValue(series.Id, out var inheritance))
                    {
                        mangaInheritance[series.Id] = inheritance = Paperbunkr.Data.Metadata.Manga.MangaSeriesInheritance.Load(context, series.Id);
                    }

                    inheritance?.Apply(issue);
                }

                series.Issues.Add(issue);
                context.Issues.Add(issue);

                if (EmbeddedMetronIds.TryRead(file) is { } metronIds)
                {
                    embeddedMetronIds.Add((issue, metronIds));
                }

                FillPageCount(issue, file);
                addedIssues.Add(issue);
                issuesAdded++;
                seriesTouched.Add(seriesName);
            }
            catch
            {
            }

            progress.Report((++done, total));
        }

        context.SaveChanges();

        foreach (var proposal in autoAcceptedSeriesProposals)
        {
            SeriesReassignmentResolver.Apply(context, proposal);
        }

        foreach (var (issue, metronIds) in embeddedMetronIds)
        {
            try
            {
                metronIds.ApplyTo(context, issue);
            }
            catch (DbUpdateException)
            {
            }
        }

        SyncEntityIndexes(context, addedIssues.Select(i => i.Id));

        if (issuesAdded > 0)
        {
            ScanAlertService?.CheckForNewGroupsAsync().GetAwaiter().GetResult();
        }

        var addedIssueIds = addedIssues.Select(i => i.Id).ToList();
        HealReadingLists(addedIssueIds);
        return new LibraryFolderScanResult(issuesAdded, seriesTouched.Count, addedIssueIds);
    }

    internal static void SyncEntityIndexes(PaperbunkrDbContext context, IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToList();
        try
        {
            Paperbunkr.Data.Metadata.EntityIndexSync.SyncIssues(context, ids);
        }
        catch (DbUpdateException)
        {
            foreach (int id in ids)
            {
                try
                {
                    Paperbunkr.Data.Metadata.EntityIndexSync.SyncIssue(context, id);
                }
                catch (DbUpdateException)
                {
                }
            }
        }
    }

    public async Task<LibraryMetadataSyncResult> SyncMetadataAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(() => SyncMetadata(progress, ct), ct);
    }

    private LibraryMetadataSyncResult SyncMetadata(IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        int total;
        using (var counting = _contextFactory())
        {
            total = counting.Issues.Count(i => i.FilePath != null);
        }

        int done = 0;
        int issuesUpdated = 0;
        int lastId = 0;
        var identityChangedIds = new HashSet<int>();
        progress.Report((0, total));

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            int pageCount;
            using (var context = _contextFactory())
            {
                int cursor = lastId;
                var issues = context.Issues.Include(i => i.Tags)
                    .Where(i => i.FilePath != null && i.Id > cursor)
                    .OrderBy(i => i.Id)
                    .Take(PageSize)
                    .ToList();
                pageCount = issues.Count;
                if (pageCount == 0)
                {
                    break;
                }

                var identityBefore = ReadingListHealingCoordinator.Capture(context, issues.Select(i => i.Id));

                foreach (var issue in issues)
                {
                    ct.ThrowIfCancellationRequested();

                    try
                    {
                        if (File.Exists(issue.FilePath))
                        {
                            var embeddedInfo = EmbeddedComicInfoReader.TryRead(issue.FilePath!);
                            if (embeddedInfo is not null)
                            {
                                CeLibraryMigrator.MapStoryFields(embeddedInfo, issue, onlyIfBlank: true);
                            }

                            EmbeddedSidecarReader.TryRead(issue.FilePath!)?.ApplyTo(issue, onlyIfBlank: true);
                        }
                    }
                    catch
                    {
                    }

                    progress.Report((++done, total));
                }

                lastId = issues[^1].Id;
                context.ChangeTracker.DetectChanges();
                var modifiedIds = context.ChangeTracker.Entries<Issue>()
                    .Where(e => e.State == Microsoft.EntityFrameworkCore.EntityState.Modified)
                    .Select(e => e.Entity.Id)
                    .Union(context.ChangeTracker.Entries<IssueTag>()
                        .Where(e => e.State is Microsoft.EntityFrameworkCore.EntityState.Added or Microsoft.EntityFrameworkCore.EntityState.Modified)
                        .Select(e => e.Entity.IssueId))
                    .ToList();
                issuesUpdated += modifiedIds.Count;
                context.SaveChanges();
                SyncEntityIndexes(context, modifiedIds);
                var identityAfter = ReadingListHealingCoordinator.Capture(context, issues.Select(i => i.Id));
                identityChangedIds.UnionWith(ReadingListHealingCoordinator.Changed(identityBefore, identityAfter));
            }

            if (pageCount < PageSize)
            {
                break;
            }

            SweepPaging.PauseBetweenPages(ct);
        }

        ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(_contextFactory, identityChangedIds.ToList()));
        return new LibraryMetadataSyncResult(issuesUpdated);
    }

    internal int PageSize { get; set; } = SweepPaging.DefaultPageSize;

    public async Task<LibrarySeriesResyncResult> ResyncSeriesFromFileAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(() => ResyncSeriesFromFile(progress, ct), ct);
    }

    private LibrarySeriesResyncResult ResyncSeriesFromFile(IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        int total;
        using (var counting = _contextFactory())
        {
            total = counting.Issues.Count(i => i.FilePath != null);
        }

        int done = 0;
        int reassigned = 0;
        int lastId = 0;
        var identityChangedIds = new HashSet<int>();
        progress.Report((0, total));

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            int pageCount;
            using (var context = _contextFactory())
            {
                int cursor = lastId;
                var issues = context.Issues.Include(i => i.Series)
                    .Where(i => i.FilePath != null && i.Id > cursor)
                    .OrderBy(i => i.Id)
                    .Take(PageSize)
                    .ToList();
                pageCount = issues.Count;
                if (pageCount == 0)
                {
                    break;
                }

                lastId = issues[^1].Id;
                var identityBefore = ReadingListHealingCoordinator.Capture(context, issues.Select(i => i.Id), includeSeriesIssues: true);
                foreach (var issue in issues)
                {
                    ct.ThrowIfCancellationRequested();

                    try
                    {
                        if (File.Exists(issue.FilePath))
                        {
                            var embeddedInfo = EmbeddedComicInfoReader.TryRead(issue.FilePath!);
                            string? embeddedSeriesName = string.IsNullOrWhiteSpace(embeddedInfo?.Series) ? null : embeddedInfo!.Series.Trim();
                            if (embeddedSeriesName is not null
                                && !string.Equals(issue.Series?.Name, embeddedSeriesName, StringComparison.OrdinalIgnoreCase))
                            {
                                SeriesReassignmentResolver.Apply(context, new MetadataProposal { Issue = issue, ProposedValue = embeddedSeriesName });
                                reassigned++;
                            }
                        }
                    }
                    catch
                    {
                    }

                    progress.Report((++done, total));
                }

                var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
                identityChangedIds.UnionWith(ReadingListHealingCoordinator.Changed(identityBefore, identityAfter));
            }

            if (pageCount < PageSize)
            {
                break;
            }

            SweepPaging.PauseBetweenPages(ct);
        }

        ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(_contextFactory, identityChangedIds.ToList()));
        return new LibrarySeriesResyncResult(reassigned);
    }

    public void RunContentTypeSweepIfDue()
    {
        try
        {
            using var context = _contextFactory();
            if (!ShouldRunContentTypeSweep(context.GetOrCreateAppSettings().LastContentTypeSweepUtc, DateTime.UtcNow))
            {
                return;
            }
        }
        catch (Exception)
        {
            return;
        }

        try
        {
            RunContentTypeSweepCore(CancellationToken.None);
        }
        catch (Exception)
        {
        }
    }

    public int RunContentTypeSweepCore(CancellationToken ct)
    {
        using var context = _contextFactory();
        var unclassifiedSeries = context.Series
            .Where(s => s.ContentType == ContentType.Unknown && !s.ContentTypeLocked)
            .Include(s => s.Issues)
            .ToList();

        int changed = 0;
        foreach (var series in unclassifiedSeries)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var issue in series.Issues)
            {
                if (PublisherContentTypeClassifier.TryClassify(issue.Publisher, out var contentType, out var readingMode))
                {
                    if (SeriesContentTypeEditor.SetGuess(series, contentType, readingMode, ContentTypeSource.Publisher))
                    {
                        changed++;
                    }

                    break;
                }
            }
        }

        context.GetOrCreateAppSettings().LastContentTypeSweepUtc = DateTime.UtcNow;
        context.SaveChanges();
        return changed;
    }

    public static bool ShouldRunContentTypeSweep(DateTime? lastRunUtc, DateTime nowUtc) =>
        lastRunUtc is null || (nowUtc - lastRunUtc.Value).TotalDays >= 7;

    private static void ApplyParseComicPathOverride(ComicNameInfo nameInfo, string path)
    {
        if (PluginHost is null)
        {
            return;
        }

        ParsedComicPath? overrideResult = PluginHost.RunParseComicPathHookAsync(path).GetAwaiter().GetResult();
        if (overrideResult is null)
        {
            return;
        }

        if (overrideResult.Series is not null)
        {
            nameInfo.Series = overrideResult.Series;
        }

        if (overrideResult.Number is not null)
        {
            nameInfo.Number = overrideResult.Number;
        }

        if (overrideResult.Volume is int volume)
        {
            nameInfo.Volume = volume;
        }

        if (overrideResult.Year is int year)
        {
            nameInfo.Year = year;
        }
    }

    private static readonly HashSet<string> TpbFormatAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        "tpb", "trade paperback", "trade",
    };

    private static bool IsTradePaperback(string? format)
        => !string.IsNullOrWhiteSpace(format) && TpbFormatAliases.Contains(format.Trim());

    private static readonly Regex TrailingVolumeRegex = new(@"\s*,?\s*(vol(ume)?\.?)\s*\d+\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TrailingParentheticalOrHashRegex = new(@"\s*(\(\d+\)|#\d+)\s*$", RegexOptions.Compiled);

    private static string StripCollectionWording(string seriesName)
    {
        string result = seriesName;

        int colonIndex = result.IndexOf(':');
        if (colonIndex >= 0)
        {
            result = result[..colonIndex];
        }

        result = TrailingVolumeRegex.Replace(result, string.Empty);
        result = TrailingParentheticalOrHashRegex.Replace(result, string.Empty);

        return result.Trim().TrimEnd(',', '-').Trim();
    }

    internal const decimal FilenameConfidence = 0.6m;

    private static void AddFilenameProposal(PaperbunkrDbContext context, Issue issue, MetadataProposalField field, string proposedValue, AppSettings appSettings)
    {
        bool automatic = MetadataAutoApply.ShouldApply(appSettings, FilenameConfidence);
        var now = DateTime.UtcNow;
        var proposal = new MetadataProposal
        {
            Issue = issue,
            Field = field,
            CurrentValue = null,
            ProposedValue = proposedValue,
            Source = MetadataProposalSource.FilenameParser,
            Confidence = FilenameConfidence,
            Status = automatic ? MetadataProposalStatus.Accepted : MetadataProposalStatus.Pending,
            CreatedAt = now,
            ResolvedAt = automatic ? now : null,
        };

        issue.MetadataProposals.Add(proposal);
        context.MetadataProposals.Add(proposal);
    }

    private static void ImportPageSpreadPositions(PaperbunkrDbContext context, Issue issue, ComicInfo embeddedInfo)
    {
        foreach (var page in embeddedInfo.Pages)
        {
            var spread = CeLibraryMigrator.MapSpreadPosition(page.PagePosition);
            if (spread == PageSpreadPosition.Default)
            {
                continue;
            }

            context.IssuePages.Add(new IssuePage
            {
                Issue = issue,
                PageNumber = page.ImageIndex,
                SpreadPosition = spread,
            });
        }
    }
}
