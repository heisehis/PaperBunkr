using Avalonia.Media.Imaging;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Services;

public enum ThumbnailOutcome
{
    Ready,
    /// <summary>The cover couldn't be read or decoded (damaged page, format this device can't decode).</summary>
    Failed,
    /// <summary>The comic's file can't be reached; the entry is now marked inaccessible.</summary>
    Inaccessible,
}

public sealed record ThumbnailResult(ThumbnailOutcome Outcome, string? Path);

/// <summary>
/// Cover thumbnails as JPEG files in the app cache (<c>cache/thumbs/&lt;entryId&gt;.jpg</c>, <see cref="LibraryPaths.ThumbnailPath"/>),
/// made from the first page in CE page order, one at a time and off the UI thread. The folder is kept under a byte budget by
/// deleting the least recently used files (a file's write time is bumped whenever it's used; Android mounts data without
/// access times). Decoded bitmaps are not cached here: each cover control owns the bitmap it shows (<see cref="Controls.CoverImage"/>).
/// </summary>
public sealed class ThumbnailCache
{
    /// <summary>
    /// Byte budget for the thumbnail folder, set from Step 10 measurements (docs/android/foundation-evidence.md): real thumbnails at
    /// <see cref="ThumbnailWidth"/> measured 7-47 KB on the test phone, so 32 MiB holds about 700 covers even at the largest measured size
    /// and more than 1,500 at the average, against a 500-entry library (Step 3), for a negligible share of phone storage.
    /// </summary>
    public const long BudgetBytes = 32L * 1024 * 1024;

    /// <summary>
    /// Thumbnail width in pixels, set from Step 10 measurements: on the test phone (density 420 = 2.625x) a portrait tile is about 118 dp
    /// = 310 px and a landscape tile 106-126 dp (6-7 columns) = 280-330 px, so 360 px is sharp in both (at least ~9 % headroom).
    /// </summary>
    public const int ThumbnailWidth = 360;

    private readonly LibraryService library;
    private readonly LibraryPaths paths;
    private readonly long budgetBytes;
    private readonly Func<byte[], byte[]?> encode;
    private readonly TimeProvider time;
    private readonly SemaphoreSlim oneAtATime = new(1, 1);

    /// <param name="encode">Page bytes to thumbnail JPEG bytes, or null if the page can't be decoded. Defaults to Avalonia's
    /// decoder (<see cref="EncodeWithAvalonia"/>); tests pass a fake.</param>
    public ThumbnailCache(LibraryService library, LibraryPaths paths, long budgetBytes = BudgetBytes,
        Func<byte[], byte[]?>? encode = null, TimeProvider? time = null)
    {
        this.library = library ?? throw new ArgumentNullException(nameof(library));
        this.paths = paths ?? throw new ArgumentNullException(nameof(paths));
        this.budgetBytes = budgetBytes;
        this.encode = encode ?? (page => EncodeWithAvalonia(page, ThumbnailWidth));
        this.time = time ?? TimeProvider.System;
    }

    /// <summary>Returns the thumbnail's path, making it first if needed. Safe to call from any thread.</summary>
    public async Task<ThumbnailResult> EnsureAsync(Guid id, CancellationToken cancellationToken = default)
    {
        string path = paths.ThumbnailPath(id);
        await oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(path))
            {
                Touch(path);
                return new ThumbnailResult(ThumbnailOutcome.Ready, path);
            }

            var cover = await library.ReadCoverAsync(id, cancellationToken).ConfigureAwait(false);
            if (cover.Outcome == OpenOutcome.AccessLost)
                return new ThumbnailResult(ThumbnailOutcome.Inaccessible, null);
            if (cover.Bytes is null)
                return new ThumbnailResult(ThumbnailOutcome.Failed, null);

            byte[]? jpeg = await Task.Run(() => encode(cover.Bytes), cancellationToken).ConfigureAwait(false);
            if (jpeg is null)
                return new ThumbnailResult(ThumbnailOutcome.Failed, null);

            Directory.CreateDirectory(paths.ThumbnailDirectory);
            string temp = path + ".tmp";
            await File.WriteAllBytesAsync(temp, jpeg, cancellationToken).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
            Touch(path);
            EnforceBudget(keep: path);
            return new ThumbnailResult(ThumbnailOutcome.Ready, path);
        }
        finally
        {
            oneAtATime.Release();
        }
    }

    /// <summary>Bytes the thumbnail folder holds now.</summary>
    public long SizeOnDisk()
    {
        try
        {
            return Directory.Exists(paths.ThumbnailDirectory)
                ? new DirectoryInfo(paths.ThumbnailDirectory).EnumerateFiles().Sum(f => f.Length)
                : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    /// <summary>Deletes every thumbnail (Settings > Storage). Waits for a thumbnail being made, so none is half-written.</summary>
    public async Task<int> ClearAsync()
    {
        await oneAtATime.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!Directory.Exists(paths.ThumbnailDirectory))
                return 0;
            int removed = 0;
            foreach (var file in Directory.EnumerateFiles(paths.ThumbnailDirectory))
            {
                File.Delete(file);
                removed++;
            }
            return removed;
        }
        finally
        {
            oneAtATime.Release();
        }
    }

    /// <summary>Forgets a thumbnail (e.g. the entry now points at a different file).</summary>
    public void Invalidate(Guid id)
    {
        try
        {
            File.Delete(paths.ThumbnailPath(id));
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Deletes least-recently-used thumbnails until the folder fits the budget; never the one just written.</summary>
    internal void EnforceBudget(string? keep = null)
    {
        if (!Directory.Exists(paths.ThumbnailDirectory))
            return;
        var files = new DirectoryInfo(paths.ThumbnailDirectory).GetFiles("*.jpg")
            .OrderBy(f => f.LastWriteTimeUtc)
            .ToList();
        long total = files.Sum(f => f.Length);
        foreach (var file in files)
        {
            if (total <= budgetBytes)
                break;
            if (string.Equals(file.FullName, keep is null ? null : Path.GetFullPath(keep), StringComparison.Ordinal))
                continue;
            long size = file.Length;
            try
            {
                file.Delete();
                total -= size;
            }
            catch (IOException)
            {
            }
        }
    }

    private void Touch(string path)
    {
        try
        {
            File.SetLastWriteTimeUtc(path, time.GetUtcNow().UtcDateTime);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Decodes straight to the thumbnail width (no full-size bitmap) and re-encodes as JPEG.</summary>
    public static byte[]? EncodeWithAvalonia(byte[] page, int width)
    {
        try
        {
            using var input = new MemoryStream(page, writable: false);
            // Bounded by a 1:3 box so a very tall first page (a webtoon strip) can't make a huge thumbnail.
            int decodeWidth = AvaloniaPageDecoder.FitSize(page, new Avalonia.PixelSize(width, width * 3))?.Width ?? width;
            using var bitmap = Bitmap.DecodeToWidth(input, decodeWidth, BitmapInterpolationMode.MediumQuality);
            using var output = new MemoryStream();
            bitmap.Save(output, new JpegBitmapEncoderOptions { Quality = 85 });
            return output.ToArray();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Formats Skia can't decode on this device (e.g. JXL, DjVu) land here: the tile shows its placeholder.
            return null;
        }
    }
}
