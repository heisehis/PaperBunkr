using System.Security;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Core.Library;

/// <summary>Where the library keeps its files: <c>library.db</c> (and, until imported, the foundation's <c>catalog.json</c>)
/// in the private files directory; temp copies and thumbnails in the cache directory.</summary>
public sealed record LibraryPaths(string FilesDirectory, string CacheDirectory)
{
    public string DatabasePath => Path.Combine(FilesDirectory, "library.db");

    public string TempDirectory => Path.Combine(CacheDirectory, "tmp");

    public string ThumbnailDirectory => Path.Combine(CacheDirectory, "thumbs");

    public string ThumbnailPath(Guid id) => Path.Combine(ThumbnailDirectory, id.ToString("N") + ".jpg");
}

public enum AddOutcome
{
    /// <summary>A new entry.</summary>
    Added,
    /// <summary>Rule 1 (same reference) or rule 2b (same file, still reachable): nothing new was added.</summary>
    AlreadyInLibrary,
    /// <summary>Rule 2a: the same file as an entry that had lost access; that entry now points here, progress kept.</summary>
    Reassociated,
    /// <summary>The file isn't a readable comic; see <see cref="AddResult.Error"/>.</summary>
    NotAComic,
    /// <summary>The platform wouldn't keep access to the file.</summary>
    CouldNotKeepAccess,
}

public sealed record AddResult(AddOutcome Outcome, CatalogEntry? Entry, ArchiveError? Error = null, string? Message = null);

public enum RelinkOutcome
{
    /// <summary>Rule 3a: same file found again.</summary>
    Relinked,
    /// <summary>Rule 3b, confirmed: a different file now stands in for the entry; progress clamped to it.</summary>
    RelinkedDifferentFile,
    /// <summary>Rule 3b, declined: nothing changed.</summary>
    Declined,
    /// <summary>The picked file is already a different entry in the library.</summary>
    BelongsToAnotherEntry,
    NotAComic,
    CouldNotKeepAccess,
    NotFound,
}

public sealed record RelinkResult(RelinkOutcome Outcome, CatalogEntry? Entry, ArchiveError? Error = null, string? Message = null);

public enum OpenOutcome
{
    Opened,
    /// <summary>Rule 4: the entry is now marked inaccessible; its progress is kept.</summary>
    AccessLost,
    /// <summary>The file opened but isn't readable as a comic any more (replaced, damaged).</summary>
    Unreadable,
    NotFound,
}

/// <summary>An open comic for the reader. Disposing it closes the archive and deletes any temp copy.</summary>
public sealed class OpenedComic : IDisposable
{
    private readonly SeekableStreamLease lease;

    internal OpenedComic(CatalogEntry entry, CbzArchive archive, SeekableStreamLease lease, ReadingDirection direction)
    {
        Entry = entry;
        Archive = archive;
        this.lease = lease;
        Direction = direction;
    }

    public CatalogEntry Entry { get; }

    public CbzArchive Archive { get; }

    /// <summary>The effective direction at open time.</summary>
    public ReadingDirection Direction { get; }

    public void Dispose()
    {
        Archive.Dispose();
        lease.Dispose();
    }
}

public sealed record OpenResult(OpenOutcome Outcome, OpenedComic? Comic, ArchiveError? Error = null, string? Message = null);

/// <summary>First-page bytes for a thumbnail, or why there are none.</summary>
public sealed record CoverResult(byte[]? Bytes, OpenOutcome Outcome, ArchiveError? Error);

/// <summary>
/// The library's rules, platform-free: identity, duplicates and relinking (plan rules 1-5), progress, direction, and opening
/// a comic. Every change is written straight through to the database. Access to files goes through <see cref="IAccessGrants"/>
/// so tests can fake the platform. Never writes to a source file.
/// </summary>
public sealed class LibraryService
{
    private readonly ComicRepository comics;
    private readonly SettingsRepository settings;
    private readonly IAccessGrants grants;
    private readonly TimeProvider time;
    private readonly Func<string, long?>? freeSpace;
    private readonly Catalog catalog;
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool hasEverAdded;

    /// <summary>
    /// Loads the library from <paramref name="database"/>. On the first start of a build with SQLite, the foundation's
    /// <c>catalog.json</c> in <see cref="LibraryPaths.FilesDirectory"/> is imported first (<see cref="CatalogJsonImporter"/>).
    /// Entries are kept in memory (5,000 is a few MB) and every change is written straight through to the database.
    /// </summary>
    public LibraryService(Database database, IAccessGrants grants, LibraryPaths paths, TimeProvider? time = null, Func<string, long?>? freeSpace = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        this.grants = grants ?? throw new ArgumentNullException(nameof(grants));
        Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        this.time = time ?? TimeProvider.System;
        this.freeSpace = freeSpace;
        comics = new ComicRepository(database);
        settings = new SettingsRepository(database);

        // Plan "Memory and streams": leftover temp copies from a previous run are removed on start.
        SweptTempFiles = SeekableStreamAdapter.SweepTempDirectory(paths.TempDirectory);
        ImportResult = new CatalogJsonImporter(database).ImportIfNeeded(paths.FilesDirectory);
        catalog = new Catalog
        {
            Entries = comics.GetAll().ToList(),
            LastUsedDirection = Enum.TryParse<ReadingDirection>(settings.Get(SettingKeys.LastUsedDirection), out var last)
                && Enum.IsDefined(last) ? last : null,
        };
        hasEverAdded = settings.Get(SettingKeys.HasEverAdded) == "true" || catalog.Entries.Count != 0;
        if (database.RecoveryMessage is { } recovery)
            LoadProblem = new CatalogLoadProblem(database.PreservedPath ?? string.Empty, recovery);
        StartupMessage = ImportResult.Outcome == CatalogImportOutcome.Failed ? ImportResult.Message : null;
    }

    public LibraryPaths Paths { get; }

    /// <summary>The <c>Settings</c> table of this library's database (theme, reader defaults).</summary>
    public SettingsRepository Settings => settings;

    /// <summary>Set when the library database couldn't be used and was preserved under another name (design §7); the UI
    /// reports it.</summary>
    public CatalogLoadProblem? LoadProblem { get; }

    /// <summary>Set when the <c>catalog.json</c> import failed this start (the file was kept; the next start retries).</summary>
    public string? StartupMessage { get; }

    /// <summary>What the start-up import of <c>catalog.json</c> did; the app logs it.</summary>
    public CatalogImportResult ImportResult { get; }

    /// <summary>How many leftover temp copies the startup sweep removed.</summary>
    public int SweptTempFiles { get; }

    public IReadOnlyList<CatalogEntry> Entries => catalog.Entries;

    public bool HasEverAdded => hasEverAdded;

    public ReadingDirection? LastUsedDirection => catalog.LastUsedDirection;

    public CatalogEntry? Find(Guid id) => catalog.Entries.Find(e => e.Id == id);

    public ReadingDirection GetEffectiveDirection(Guid id)
    {
        var entry = Find(id) ?? throw new KeyNotFoundException($"No library entry {id}.");
        return DirectionResolver.Resolve(entry.DirectionOverride, entry.Manga, catalog.LastUsedDirection);
    }

    // ---------------------------------------------------------------- add (rules 1 and 2)

    public async Task<AddResult> AddAsync(IComicSource picked, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(picked);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string reference;
            try
            {
                reference = await grants.TakeAsync(picked, cancellationToken).ConfigureAwait(false);
            }
            catch (AccessGrantException ex)
            {
                return new AddResult(AddOutcome.CouldNotKeepAccess, null, null, ex.Message);
            }

            var sourceRef = new ComicSourceRef(reference, picked.DisplayName, picked.Size, picked.LastModified);
            var sameReference = FindByReference(reference);

            Inspection inspection;
            try
            {
                inspection = await InspectAsync(picked, cancellationToken).ConfigureAwait(false);
            }
            catch (ArchiveException ex)
            {
                if (sameReference is null)
                    await ReleaseIfUnusedAsync(reference).ConfigureAwait(false);
                return new AddResult(AddOutcome.NotAComic, sameReference, ex.Error, ex.Message);
            }
            catch (Exception ex) when (IsAccessFailure(ex))
            {
                if (sameReference is null)
                    await ReleaseIfUnusedAsync(reference).ConfigureAwait(false);
                return new AddResult(AddOutcome.NotAComic, sameReference, ArchiveError.AccessLost, ex.Message);
            }

            // Rule 1: same reference already in the catalog -> refresh metadata, no new entry. The grant is shared with that
            // entry, so it is not released.
            if (sameReference is not null)
            {
                sameReference.Source = sourceRef;
                Apply(sameReference, inspection);
                sameReference.Inaccessible = null;
                Save(sameReference);
                return new AddResult(AddOutcome.AlreadyInLibrary, sameReference);
            }

            // Rule 2: new reference, same content as an existing entry.
            var sameFile = catalog.Entries.Where(e => e.Fingerprint == inspection.Fingerprint).ToList();
            if (sameFile.Count > 0)
            {
                foreach (var candidate in sameFile)
                {
                    if (await IsReachableAsync(candidate, cancellationToken).ConfigureAwait(false))
                    {
                        // 2b: still reachable -> already in the library; give the new grant back.
                        await ReleaseIfUnusedAsync(reference).ConfigureAwait(false);
                        Save(sameFile.ToArray()); // IsReachableAsync may have cleared or set flags
                        return new AddResult(AddOutcome.AlreadyInLibrary, candidate);
                    }
                }
                // 2a: every match is inaccessible -> reassociate the first, keep its Id, progress and override.
                var target = sameFile[0];
                string oldReference = target.Source.Reference;
                target.Source = sourceRef;
                target.Inaccessible = null;
                Apply(target, inspection);
                Save(sameFile.ToArray());
                await ReleaseIfUnusedAsync(oldReference).ConfigureAwait(false);
                return new AddResult(AddOutcome.Reassociated, target);
            }

            var entry = new CatalogEntry
            {
                Id = Guid.NewGuid(),
                Source = sourceRef,
                Fingerprint = inspection.Fingerprint,
                Progress = ReadingProgress.Start,
                AddedTime = time.GetUtcNow(),
            };
            Apply(entry, inspection);
            catalog.Entries.Add(entry);
            Save(entry);
            return new AddResult(AddOutcome.Added, entry);
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- relink (rule 3)

    /// <param name="confirmDifferentFile">Asked when the picked file's fingerprint differs: "This looks like a different file.
    /// Use it anyway?". Return true to use it.</param>
    public async Task<RelinkResult> RelinkAsync(Guid id, IComicSource picked, Func<CatalogEntry, Task<bool>> confirmDifferentFile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(picked);
        ArgumentNullException.ThrowIfNull(confirmDifferentFile);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entry = Find(id);
            if (entry is null)
                return new RelinkResult(RelinkOutcome.NotFound, null);

            string reference;
            try
            {
                reference = await grants.TakeAsync(picked, cancellationToken).ConfigureAwait(false);
            }
            catch (AccessGrantException ex)
            {
                return new RelinkResult(RelinkOutcome.CouldNotKeepAccess, entry, null, ex.Message);
            }

            string oldReference = entry.Source.Reference;
            var other = FindByReference(reference);
            if (other is not null && other.Id != entry.Id)
                return new RelinkResult(RelinkOutcome.BelongsToAnotherEntry, other); // grant is that entry's; keep it

            Inspection inspection;
            try
            {
                inspection = await InspectAsync(picked, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is ArchiveException || IsAccessFailure(ex))
            {
                if (reference != oldReference)
                    await ReleaseIfUnusedAsync(reference).ConfigureAwait(false);
                return new RelinkResult(RelinkOutcome.NotAComic, entry, (ex as ArchiveException)?.Error ?? ArchiveError.AccessLost, ex.Message);
            }

            var sourceRef = new ComicSourceRef(reference, picked.DisplayName, picked.Size, picked.LastModified);
            RelinkOutcome outcome;
            if (inspection.Fingerprint == entry.Fingerprint)
            {
                outcome = RelinkOutcome.Relinked;
            }
            else if (await confirmDifferentFile(entry).ConfigureAwait(false))
            {
                outcome = RelinkOutcome.RelinkedDifferentFile;
                entry.Fingerprint = inspection.Fingerprint;
            }
            else
            {
                if (reference != oldReference)
                    await ReleaseIfUnusedAsync(reference).ConfigureAwait(false);
                return new RelinkResult(RelinkOutcome.Declined, entry);
            }

            entry.Source = sourceRef;
            entry.Inaccessible = null;
            Apply(entry, inspection); // also clamps progress to the (possibly new) page count
            Save(entry);
            if (reference != oldReference)
                await ReleaseIfUnusedAsync(oldReference).ConfigureAwait(false);
            return new RelinkResult(outcome, entry);
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- remove (rule 5)

    /// <summary>Releases the grant, deletes the entry and its thumbnail. Never touches the source file.</summary>
    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entry = Find(id);
            if (entry is null)
                return false;
            catalog.Entries.Remove(entry);
            comics.Delete(id);
            await ReleaseIfUnusedAsync(entry.Source.Reference).ConfigureAwait(false);
            SeekableStreamAdapter.TryDelete(Paths.ThumbnailPath(id));
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- grant reconciliation

    /// <summary>
    /// Releases every persisted grant that no entry uses. Grants can leak when the process dies between taking a grant and
    /// saving the catalog, or when a release fails; Android caps how many an app may hold, so the library cleans up at
    /// startup. Runs under the library's lock, so it can't race an add or relink that has taken a grant but not saved yet.
    /// </summary>
    /// <returns>The references that were released.</returns>
    public async Task<IReadOnlyList<string>> ReconcileGrantsAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var held = await grants.ListHeldAsync(cancellationToken).ConfigureAwait(false);
            var released = new List<string>();
            foreach (var reference in held)
            {
                if (FindByReference(reference) is not null)
                    continue;
                try
                {
                    await grants.ReleaseAsync(reference, cancellationToken).ConfigureAwait(false);
                    released.Add(reference);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Best effort; try again next start.
                }
            }
            return released;
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- open (rule 4)

    public async Task<OpenResult> OpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entry = Find(id);
            if (entry is null)
                return new OpenResult(OpenOutcome.NotFound, null);

            SeekableStreamLease? lease = null;
            CbzArchive? archive = null;
            try
            {
                var source = await grants.ResolveAsync(entry.Source.Reference, cancellationToken).ConfigureAwait(false);
                var stream = await source.OpenReadAsync(cancellationToken).ConfigureAwait(false);
                lease = await SeekableStreamAdapter.EnsureSeekableAsync(stream, Paths.TempDirectory, source.Size ?? entry.Source.Size,
                    freeSpace, cancellationToken).ConfigureAwait(false);
                archive = CbzArchive.Open(lease.Stream, leaveOpen: true);

                if (archive.Pages.Count != entry.PageCount)
                {
                    // Replaced in place behind the same reference: follow it, keep progress within range.
                    entry.Fingerprint = await Fingerprint.ComputeAsync(lease.Stream, cancellationToken).ConfigureAwait(false);
                    entry.PageCount = archive.Pages.Count;
                    entry.Progress = entry.Progress.ClampedTo(entry.PageCount);
                }
                entry.Inaccessible = null;

                var direction = DirectionResolver.Resolve(entry.DirectionOverride, entry.Manga, catalog.LastUsedDirection);
                // CE: opening a book sets the display's current direction (when the book states one), and the display's
                // direction is what persists; see DirectionResolver.
                catalog.LastUsedDirection = direction;
                Log?.Invoke($"open {entry.Id.ToString("N")[..8]}: {archive.Pages.Count} pages, {direction}");
                Save(entry);
                var opened = new OpenedComic(entry, archive, lease, direction);
                archive = null;
                lease = null;
                return new OpenResult(OpenOutcome.Opened, opened);
            }
            catch (Exception ex) when (IsAccessFailure(ex) || ex is ArchiveException { Error: ArchiveError.AccessLost })
            {
                MarkInaccessibleCore(entry, ex.Message);
                return new OpenResult(OpenOutcome.AccessLost, null, ArchiveError.AccessLost, ex.Message);
            }
            catch (ArchiveException ex)
            {
                return new OpenResult(OpenOutcome.Unreadable, null, ex.Error, ex.Message);
            }
            finally
            {
                archive?.Dispose();
                if (lease is not null)
                    await lease.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- cover (thumbnails)

    /// <summary>
    /// The bytes of the first page in CE page order, for a thumbnail. Unlike <see cref="OpenAsync"/> this changes nothing
    /// about reading (no last-used direction, no progress); lost access is still recorded on the entry (rule 4).
    /// </summary>
    public async Task<CoverResult> ReadCoverAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entry = Find(id);
            if (entry is null)
                return new CoverResult(null, OpenOutcome.NotFound, null);
            try
            {
                var source = await grants.ResolveAsync(entry.Source.Reference, cancellationToken).ConfigureAwait(false);
                var stream = await source.OpenReadAsync(cancellationToken).ConfigureAwait(false);
                await using var lease = await SeekableStreamAdapter.EnsureSeekableAsync(stream, Paths.TempDirectory,
                    source.Size ?? entry.Source.Size, freeSpace, cancellationToken).ConfigureAwait(false);
                using var archive = CbzArchive.Open(lease.Stream, leaveOpen: true);
                if (entry.Inaccessible is not null)
                {
                    entry.Inaccessible = null;
                    Save(entry);
                }
                return new CoverResult(archive.ReadPage(0), OpenOutcome.Opened, null);
            }
            catch (Exception ex) when (IsAccessFailure(ex) || ex is ArchiveException { Error: ArchiveError.AccessLost })
            {
                MarkInaccessibleCore(entry, ex.Message);
                return new CoverResult(null, OpenOutcome.AccessLost, ArchiveError.AccessLost);
            }
            catch (ArchiveException ex)
            {
                return new CoverResult(null, OpenOutcome.Unreadable, ex.Error);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- progress and direction

    /// <summary>Records the page the reader is on (CE rule: never lowers <see cref="ReadingProgress.LastPageRead"/>).</summary>
    public void UpdateProgress(Guid id, int currentPage)
    {
        gate.Wait();
        try
        {
            var entry = Find(id) ?? throw new KeyNotFoundException($"No library entry {id}.");
            var next = entry.Progress.WithCurrentPage(currentPage, entry.PageCount);
            if (next == entry.Progress)
                return;
            entry.Progress = next;
            Save(entry);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>The reader's manual choice: stored for this comic and becomes the last-used direction.</summary>
    public void SetDirectionOverride(Guid id, ReadingDirection direction)
    {
        gate.Wait();
        try
        {
            var entry = Find(id) ?? throw new KeyNotFoundException($"No library entry {id}.");
            entry.DirectionOverride = direction;
            catalog.LastUsedDirection = direction;
            Log?.Invoke($"direction override {entry.Id.ToString("N")[..8]} = {direction}");
            Save(entry);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Rule 4, for a failure noticed elsewhere (e.g. a thumbnail job). Progress is never discarded.</summary>
    public void MarkInaccessible(Guid id, string reason)
    {
        gate.Wait();
        try
        {
            var entry = Find(id) ?? throw new KeyNotFoundException($"No library entry {id}.");
            MarkInaccessibleCore(entry, reason);
        }
        finally
        {
            gate.Release();
        }
    }

    // ---------------------------------------------------------------- helpers

    private sealed record Inspection(FileFingerprint Fingerprint, int PageCount, ComicInfoData Info);

    /// <summary>Opens the picked file once: fingerprint, page count, ComicInfo. Leaves nothing behind.</summary>
    private async Task<Inspection> InspectAsync(IComicSource source, CancellationToken cancellationToken)
    {
        var stream = await source.OpenReadAsync(cancellationToken).ConfigureAwait(false);
        await using var lease = await SeekableStreamAdapter.EnsureSeekableAsync(stream, Paths.TempDirectory, source.Size, freeSpace, cancellationToken)
            .ConfigureAwait(false);
        var fingerprint = await Fingerprint.ComputeAsync(lease.Stream, cancellationToken).ConfigureAwait(false);
        using var archive = CbzArchive.Open(lease.Stream, leaveOpen: true);
        return new Inspection(fingerprint, archive.Pages.Count, archive.ReadComicInfo() ?? ComicInfoData.Empty);
    }

    private static void Apply(CatalogEntry entry, Inspection inspection)
    {
        entry.Fingerprint = inspection.Fingerprint;
        entry.PageCount = inspection.PageCount;
        entry.Manga = inspection.Info.Manga;
        entry.Series = inspection.Info.Series;
        entry.Number = inspection.Info.Number;
        entry.Title = inspection.Info.Title;
        entry.Progress = entry.Progress.ClampedTo(inspection.PageCount);
    }

    /// <summary>Can this entry's stored reference still be opened? Updates its inaccessible flag either way.</summary>
    private async Task<bool> IsReachableAsync(CatalogEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            var source = await grants.ResolveAsync(entry.Source.Reference, cancellationToken).ConfigureAwait(false);
            await using var stream = await source.OpenReadAsync(cancellationToken).ConfigureAwait(false);
            entry.Inaccessible = null;
            return true;
        }
        catch (Exception ex) when (IsAccessFailure(ex))
        {
            entry.Inaccessible ??= new AccessProblem(ex.Message, time.GetUtcNow());
            return false;
        }
    }

    private void MarkInaccessibleCore(CatalogEntry entry, string reason)
    {
        entry.Inaccessible = new AccessProblem(reason, time.GetUtcNow());
        Save(entry);
    }

    private CatalogEntry? FindByReference(string reference) =>
        catalog.Entries.Find(e => string.Equals(e.Source.Reference, reference, StringComparison.Ordinal));

    /// <summary>Releases a grant unless another entry still uses the same reference (releasing it would cut that entry off).</summary>
    private async Task ReleaseIfUnusedAsync(string reference)
    {
        if (FindByReference(reference) is not null)
            return;
        try
        {
            await grants.ReleaseAsync(reference).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best effort: a grant that can't be released only costs one slot of the platform cap.
        }
    }

    /// <summary>Writes the changed entries (one transaction) and the last-used direction straight through to the database.</summary>
    private void Save(params CatalogEntry[] changedEntries)
    {
        comics.SaveAll(changedEntries.DistinctBy(e => e.Id));
        settings.Set(SettingKeys.LastUsedDirection, catalog.LastUsedDirection?.ToString() ?? string.Empty);
        if (catalog.Entries.Count != 0 && !hasEverAdded)
        {
            hasEverAdded = true;
            settings.Set(SettingKeys.HasEverAdded, "true");
        }
        Log?.Invoke($"saved {changedEntries.Length} comics, last used {catalog.LastUsedDirection?.ToString() ?? "none"}");
    }

    /// <summary>Diagnostics sink (the app routes it to logcat). Messages never include file names or titles.</summary>
    public Action<string>? Log { get; set; }

    private static bool IsAccessFailure(Exception ex) =>
        ex is ComicSourceAccessException or FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or SecurityException;
}
