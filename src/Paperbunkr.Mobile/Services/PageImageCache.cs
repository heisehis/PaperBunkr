using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Imaging;

namespace Paperbunkr.Mobile.Services;

/// <summary>A decoded page bitmap. Disposing it frees the native pixels.</summary>
public sealed class DecodedPage : IDisposable
{
    private readonly Action? onDispose;

    public DecodedPage(Bitmap bitmap, Action? onDispose = null)
    {
        Bitmap = bitmap;
        this.onDispose = onDispose;
    }

    public Bitmap Bitmap { get; }

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        Bitmap.Dispose();
        onDispose?.Invoke();
    }
}

/// <summary>Turns page bytes into a bitmap no larger than needed for a target size on screen (in device pixels).</summary>
public interface IPageDecoder
{
    /// <exception cref="Exception">Any failure means the format can't be decoded on this device.</exception>
    DecodedPage Decode(byte[] pageBytes, PixelSize target);
}

/// <summary>
/// Decodes a page just large enough to fit <c>target</c> (never upscaled): the page's real size comes from its header
/// (<see cref="ImageHeader"/>), so a very tall or very wide page is fitted by its long side instead of decoded to the screen's width.
/// For formats whose header isn't read, falls back to decoding along the screen's shorter side.
/// </summary>
public sealed class AvaloniaPageDecoder : IPageDecoder
{
    public DecodedPage Decode(byte[] pageBytes, PixelSize target)
    {
        using var stream = new MemoryStream(pageBytes, writable: false);
        var size = FitSize(pageBytes, target);
        Bitmap bitmap = size is { } fit
            ? Bitmap.DecodeToWidth(stream, fit.Width, BitmapInterpolationMode.HighQuality)
            : target.Width <= target.Height
                ? Bitmap.DecodeToWidth(stream, Math.Max(1, target.Width), BitmapInterpolationMode.HighQuality)
                : Bitmap.DecodeToHeight(stream, Math.Max(1, target.Height), BitmapInterpolationMode.HighQuality);
        return new DecodedPage(bitmap);
    }

    /// <summary>The decode size that fits the page inside <paramref name="target"/>, keeping its aspect and never enlarging it;
    /// null when the header can't be read.</summary>
    public static PixelSize? FitSize(ReadOnlySpan<byte> pageBytes, PixelSize target)
    {
        if (!ImageHeader.TryGetSize(pageBytes, out int width, out int height) || target.Width <= 0 || target.Height <= 0)
            return null;
        double scale = Math.Min(1.0, Math.Min((double)target.Width / width, (double)target.Height / height));
        // Round down: the decoder derives the height from the width, so rounding up could overshoot the screen by a few pixels.
        return new PixelSize(Math.Max(1, (int)Math.Floor(width * scale + 1e-9)), Math.Max(1, (int)Math.Floor(height * scale + 1e-9)));
    }
}

public enum PageState
{
    Loading,
    Ready,
    /// <summary>The page was read but its image format can't be decoded on this device (e.g. JXL, DjVu, HEIC on older Android).</summary>
    Unsupported,
    /// <summary>The page's data couldn't be read from the archive (damaged, unsupported compression).</summary>
    Unreadable,
}

/// <summary>One page's current state in the window.</summary>
public sealed class PageSlot
{
    internal PageSlot(int index) => Index = index;

    public int Index { get; }

    public PageState State { get; internal set; } = PageState.Loading;

    public DecodedPage? Image { get; internal set; }

    public string? Message { get; internal set; }

    /// <summary>Device-pixel size the current image was decoded for.</summary>
    internal PixelSize DecodedFor { get; set; }

    private int generation;

    internal int Generation
    {
        get => Volatile.Read(ref generation);
        set => Volatile.Write(ref generation, value);
    }
}

/// <summary>
/// The reader's bitmap window (plan "Memory and streams"): the current page plus one either side, decoded off the UI thread to about
/// screen size. Anything leaving the window is disposed at once; <see cref="ReleaseAll"/> drops everything (backgrounding). While
/// zoomed past 1:1 the current page can be re-decoded larger (<see cref="RequestDetail"/>); the old bitmap is disposed once the new one
/// is shown. Not thread-safe: call from the UI thread; it posts its own results back there.
/// </summary>
public sealed class PageImageCache : IDisposable
{
    private readonly Func<int, byte[]> readPage;
    private readonly IPageDecoder decoder;
    private readonly int pageCount;
    private readonly Dictionary<int, PageSlot> slots = new();
    // One decode at a time, current page first: a page that leaves the window while queued is skipped, and one already decoding is
    // disposed as soon as it finishes, so at most one bitmap beyond the window of three ever exists, briefly.
    private readonly SemaphoreSlim decodeLimit = new(1, 1);
    private PixelSize target;
    private bool disposed;

    public PageImageCache(int pageCount, Func<int, byte[]> readPage, IPageDecoder decoder)
    {
        this.pageCount = pageCount;
        this.readPage = readPage ?? throw new ArgumentNullException(nameof(readPage));
        this.decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
    }

    /// <summary>Raised on the UI thread when a slot's state or image changes.</summary>
    public event Action<PageSlot>? SlotChanged;

    public int CurrentIndex { get; private set; } = -1;

    /// <summary>Pages that currently hold a decoded bitmap (for tests and diagnostics).</summary>
    public int DecodedCount => slots.Values.Count(s => s.Image is not null);

    public PageSlot? Get(int index) => slots.GetValueOrDefault(index);

    /// <summary>Moves the window to <paramref name="current"/> for a screen of <paramref name="screenPixels"/>.</summary>
    public PageSlot Show(int current, PixelSize screenPixels)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        CurrentIndex = current;
        bool resized = screenPixels != target && screenPixels.Width > 0 && screenPixels.Height > 0;
        if (resized)
            target = screenPixels;

        var wanted = new[] { current, current + 1, current - 1 }.Where(i => i >= 0 && i < pageCount).ToHashSet();
        foreach (var index in slots.Keys.Where(i => !wanted.Contains(i)).ToList())
        {
            Drop(slots[index]);
            slots.Remove(index);
        }
        foreach (var index in new[] { current, current + 1, current - 1 })
        {
            if (!wanted.Contains(index))
                continue;
            if (!slots.TryGetValue(index, out var slot))
            {
                slot = new PageSlot(index);
                slots[index] = slot;
                Load(slot, target);
            }
            else if (resized && slot.State == PageState.Ready && slot.DecodedFor != target)
            {
                Load(slot, target); // rotation: decode again for the new screen shape
            }
        }
        return slots[current];
    }

    /// <summary>The current page is shown larger than its bitmap (zoomed past 1:1): decode it again at <paramref name="larger"/>.</summary>
    public void RequestDetail(int index, PixelSize larger)
    {
        if (!slots.TryGetValue(index, out var slot) || slot.State != PageState.Ready)
            return;
        if (slot.DecodedFor.Width >= larger.Width && slot.DecodedFor.Height >= larger.Height)
            return;
        Load(slot, larger);
    }

    /// <summary>Backgrounding or trim-memory: drop every bitmap. <see cref="Show"/> decodes again on return.</summary>
    public void ReleaseAll()
    {
        foreach (var slot in slots.Values)
            Drop(slot);
        slots.Clear();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        ReleaseAll();
    }

    private void Drop(PageSlot slot)
    {
        slot.Generation++;
        slot.Image?.Dispose();
        slot.Image = null;
    }

    private void Load(PageSlot slot, PixelSize size)
    {
        int generation = ++slot.Generation;
        if (size.Width <= 0 || size.Height <= 0)
            size = new PixelSize(1080, 1920); // before the first layout: a phone-sized guess, replaced on the next Show
        _ = Task.Run(async () =>
        {
            await decodeLimit.WaitAsync().ConfigureAwait(false);
            if (disposed || generation != slot.Generation)
            {
                decodeLimit.Release(); // left the window while queued: don't decode it at all
                return;
            }
            var state = PageState.Unreadable;
            DecodedPage? image = null;
            string? message = null;
            try
            {
                byte[]? bytes = null;
                try
                {
                    bytes = readPage(slot.Index);
                }
                catch (ArchiveException ex)
                {
                    message = ex.Message;
                }
                if (bytes is not null)
                {
                    try
                    {
                        image = decoder.Decode(bytes, size);
                        state = PageState.Ready;
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        state = PageState.Unsupported;
                        message = "This page's image format isn't supported on this device.";
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                // The comic was closed while this page was loading; the post below discards it.
            }
            finally
            {
                decodeLimit.Release();
            }
            if (generation != slot.Generation)
            {
                image?.Dispose(); // left the window while decoding: free it now, not after a trip to the UI thread
                return;
            }
            Dispatcher.UIThread.Post(() =>
            {
                if (disposed || generation != slot.Generation || !slots.TryGetValue(slot.Index, out var live) || live != slot)
                {
                    image?.Dispose();
                    return;
                }
                DecodedPage? old = null;
                if (image is not null)
                {
                    old = slot.Image;
                    slot.Image = image;
                    slot.State = PageState.Ready;
                    slot.Message = null;
                    slot.DecodedFor = size;
                }
                else if (slot.Image is not null)
                {
                    return; // a failed re-decode (detail or rotation) keeps the bitmap already shown
                }
                else
                {
                    slot.State = state;
                    slot.Message = message;
                }
                SlotChanged?.Invoke(slot);
                old?.Dispose(); // after the view has switched to the new bitmap
            });
        });
    }
}
