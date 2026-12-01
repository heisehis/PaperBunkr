using Avalonia.Media.Imaging;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Services;

public enum ThumbnailOutcome
{
    Ready,
    Failed,
    Inaccessible,
}

public sealed record ThumbnailResult(ThumbnailOutcome Outcome, string? Path);

public sealed class ThumbnailCache
{
    public const long BudgetBytes = 32L * 1024 * 1024;

    public const int ThumbnailWidth = 360;

    private readonly LibraryService library;
    private readonly LibraryPaths paths;
    private readonly long budgetBytes;
    private readonly Func<byte[], byte[]?> encode;
    private readonly TimeProvider time;
    private readonly SemaphoreSlim oneAtATime = new(1, 1);

    public ThumbnailCache(LibraryService library, LibraryPaths paths, long budgetBytes = BudgetBytes,
        Func<byte[], byte[]?>? encode = null, TimeProvider? time = null)
    {
        this.library = library ?? throw new ArgumentNullException(nameof(library));
        this.paths = paths ?? throw new ArgumentNullException(nameof(paths));
        this.budgetBytes = budgetBytes;
        this.encode = encode ?? (page => EncodeWithAvalonia(page, ThumbnailWidth));
        this.time = time ?? TimeProvider.System;
    }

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

    public static byte[]? EncodeWithAvalonia(byte[] page, int width)
    {
        try
        {
            using var input = new MemoryStream(page, writable: false);
            int decodeWidth = AvaloniaPageDecoder.FitSize(page, new Avalonia.PixelSize(width, width * 3))?.Width ?? width;
            using var bitmap = Bitmap.DecodeToWidth(input, decodeWidth, BitmapInterpolationMode.MediumQuality);
            using var output = new MemoryStream();
            bitmap.Save(output, new JpegBitmapEncoderOptions { Quality = 85 });
            return output.ToArray();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
