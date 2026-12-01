using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Source;

public static class SeekableStreamAdapter
{
    internal const long FreeSpaceReserveBytes = 64L * 1024 * 1024;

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

    private static bool IsDiskFull(IOException ex) => (ex.HResult & 0xFFFF) is 0x70 or 0x27 or 28;
}

public sealed class SeekableStreamLease : IDisposable, IAsyncDisposable
{
    internal SeekableStreamLease(Stream stream, string? tempPath)
    {
        Stream = stream;
        TempPath = tempPath;
    }

    public Stream Stream { get; }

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
