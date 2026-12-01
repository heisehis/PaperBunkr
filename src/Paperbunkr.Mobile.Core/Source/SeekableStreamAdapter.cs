using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Source;

/// <summary>
/// The temp-copy strategy from the plan's "Memory and streams": a non-seekable source stream is copied to
/// <c>cache/tmp/&lt;guid&gt;.cbz</c> (after checking free space when the size is known), and the copy is deleted when the
/// returned lease is disposed, on failure, and by <see cref="SweepTempDirectory"/> on the next start. A seekable stream is
/// used as-is. <see cref="System.IO.Compression.ZipArchive"/> must never see a non-seekable stream: it would buffer the
/// whole archive in memory.
/// </summary>
public static class SeekableStreamAdapter
{
    /// <summary>Space kept free on the device beyond the copy itself.</summary>
    internal const long FreeSpaceReserveBytes = 64L * 1024 * 1024;

    /// <param name="source">Takes ownership: disposed when the lease is (or immediately, after copying).</param>
    /// <param name="tempDirectory">The app cache's <c>tmp</c> folder; created if missing.</param>
    /// <param name="expectedSize">The provider-reported size, if any, for the free-space check.</param>
    /// <param name="availableFreeSpace">Free bytes for a directory, or null if unknown. Defaults to <see cref="DriveInfo"/>.</param>
    public static async Task<SeekableStreamLease> EnsureSeekableAsync(Stream source, string tempDirectory, long? expectedSize,
        Func<string, long?>? availableFreeSpace = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrEmpty(tempDirectory);
        if (source.CanSeek)
            return new SeekableStreamLease(source, null);

        string? tempPath = null;
        try
        {
            Directory.CreateDirectory(tempDirectory);
            long? free = (availableFreeSpace ?? DefaultFreeSpace)(tempDirectory);
            if (expectedSize is long size && free is long available && size + FreeSpaceReserveBytes > available)
                throw new ArchiveException(ArchiveError.NotEnoughSpace, "There isn't enough free space to open this comic from its provider.");

            tempPath = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".cbz");
            var copy = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920,
                FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            try
            {
                await using (source.ConfigureAwait(false))
                {
                    await source.CopyToAsync(copy, 81920, cancellationToken).ConfigureAwait(false);
                }
                copy.Position = 0;
            }
            catch (IOException ex) when (IsDiskFull(ex))
            {
                await copy.DisposeAsync().ConfigureAwait(false);
                throw new ArchiveException(ArchiveError.NotEnoughSpace, "There isn't enough free space to open this comic from its provider.", ex);
            }
            catch
            {
                await copy.DisposeAsync().ConfigureAwait(false);
                throw;
            }
            return new SeekableStreamLease(copy, tempPath);
        }
        catch
        {
            await source.DisposeAsync().ConfigureAwait(false);
            if (tempPath is not null)
                TryDelete(tempPath);
            throw;
        }
    }

    /// <summary>Deletes every leftover temp copy. Call once at startup, before anything opens a comic.</summary>
    /// <returns>How many files were removed.</returns>
    public static int SweepTempDirectory(string tempDirectory)
    {
        if (!Directory.Exists(tempDirectory))
            return 0;
        int removed = 0;
        foreach (var file in Directory.EnumerateFiles(tempDirectory))
        {
            if (TryDelete(file))
                removed++;
        }
        return removed;
    }

    internal static bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path))
                return false;
            File.Delete(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static long? DefaultFreeSpace(string directory)
    {
        try
        {
            return new DriveInfo(Path.GetFullPath(directory)).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // ERROR_DISK_FULL / ERROR_HANDLE_DISK_FULL on Windows; ENOSPC (28) elsewhere.
    private static bool IsDiskFull(IOException ex) => (ex.HResult & 0xFFFF) is 0x70 or 0x27 or 28;
}

/// <summary>A seekable stream for one read session; disposing it disposes the stream and deletes any temp copy.</summary>
public sealed class SeekableStreamLease : IDisposable, IAsyncDisposable
{
    internal SeekableStreamLease(Stream stream, string? tempPath)
    {
        Stream = stream;
        TempPath = tempPath;
    }

    public Stream Stream { get; }

    /// <summary>The temp copy's path, or null when the source was already seekable.</summary>
    public string? TempPath { get; }

    public void Dispose()
    {
        Stream.Dispose();
        if (TempPath is not null)
            SeekableStreamAdapter.TryDelete(TempPath);
    }

    public async ValueTask DisposeAsync()
    {
        await Stream.DisposeAsync().ConfigureAwait(false);
        if (TempPath is not null)
            SeekableStreamAdapter.TryDelete(TempPath);
    }
}
