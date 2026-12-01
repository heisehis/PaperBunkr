using System.Security;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Core.Library;

public sealed record LibraryPaths(string FilesDirectory, string CacheDirectory)
{
    public string DatabasePath => Path.Combine(FilesDirectory, "library.db");

    public string TempDirectory => Path.Combine(CacheDirectory, "tmp");

    public string ThumbnailDirectory => Path.Combine(CacheDirectory, "thumbs");

    public string ThumbnailPath(Guid id) => Path.Combine(ThumbnailDirectory, id.ToString("N") + ".jpg");
}

public enum AddOutcome
{
    Added,
    AlreadyInLibrary,
    Reassociated,
    NotAComic,
    CouldNotKeepAccess,
}

public sealed record AddResult(AddOutcome Outcome, CatalogEntry? Entry, ArchiveError? Error = null, string? Message = null);

public enum RelinkOutcome
{
    Relinked,
    RelinkedDifferentFile,
    Declined,
    BelongsToAnotherEntry,
    NotAComic,
    CouldNotKeepAccess,
    NotFound,
}

public sealed record RelinkResult(RelinkOutcome Outcome, CatalogEntry? Entry, ArchiveError? Error = null, string? Message = null);

public enum OpenOutcome
{
    Opened,
    AccessLost,
    Unreadable,
    NotFound,
}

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

    public ReadingDirection Direction { get; }

    public void Dispose()
    {
        Archive.Dispose();
        lease.Dispose();
    }
}

public sealed record OpenResult(OpenOutcome Outcome, OpenedComic? Comic, ArchiveError? Error = null, string? Message = null);

public sealed record CoverResult(byte[]? Bytes, OpenOutcome Outcome, ArchiveError? Error);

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

    public LibraryService(Database database, IAccessGrants grants, LibraryPaths paths, TimeProvider? time = null, Func<string, long?>? freeSpace = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        this.grants = grants ?? throw new ArgumentNullException(nameof(grants));
        Paths = paths ?? throw new ArgumentNullException(nameof(paths));
        this.time = time ?? TimeProvider.System;
        this.freeSpace = freeSpace;
        comics = new ComicRepository(database);
        settings = new SettingsRepository(database);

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

    public SettingsRepository Settings => settings;

    public CatalogLoadProblem? LoadProblem { get; }

    public string? StartupMessage { get; }

    public CatalogImportResult ImportResult { get; }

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

            if (sameReference is not null)
            {
                sameReference.Source = sourceRef;
                Apply(sameReference, inspection);
                sameReference.Inaccessible = null;
                Save(sameReference);
                return new AddResult(AddOutcome.AlreadyInLibrary, sameReference);
            }

            var sameFile = catalog.Entries.Where(e => e.Fingerprint == inspection.Fingerprint).ToList();
            if (sameFile.Count > 0)
            {
                foreach (var candidate in sameFile)
                {
                    if (await IsReachableAsync(candidate, cancellationToken).ConfigureAwait(false))
                    {
                        await ReleaseIfUnusedAsync(reference).ConfigureAwait(false);
                        Save(sameFile.ToArray());
                        return new AddResult(AddOutcome.AlreadyInLibrary, candidate);
                    }
                }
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
                return new RelinkResult(RelinkOutcome.BelongsToAnotherEntry, other);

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
            Apply(entry, inspection);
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
                }
            }
            return released;
        }
        finally
        {
            gate.Release();
        }
    }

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
                    entry.Fingerprint = await Fingerprint.ComputeAsync(lease.Stream, cancellationToken).ConfigureAwait(false);
                    entry.PageCount = archive.Pages.Count;
                    entry.Progress = entry.Progress.ClampedTo(entry.PageCount);
                }
                entry.Inaccessible = null;

                var direction = DirectionResolver.Resolve(entry.DirectionOverride, entry.Manga, catalog.LastUsedDirection);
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

    private sealed record Inspection(FileFingerprint Fingerprint, int PageCount, ComicInfoData Info);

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
        }
    }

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

    public Action<string>? Log { get; set; }

    private static bool IsAccessFailure(Exception ex) =>
        ex is ComicSourceAccessException or FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException or SecurityException;
}
