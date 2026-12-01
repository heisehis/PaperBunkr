using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Imaging;

namespace Paperbunkr.Mobile.Services;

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

public interface IPageDecoder
{
    DecodedPage Decode(byte[] pageBytes, PixelSize target);
}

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

    public static PixelSize? FitSize(ReadOnlySpan<byte> pageBytes, PixelSize target)
    {
        if (!ImageHeader.TryGetSize(pageBytes, out int width, out int height) || target.Width <= 0 || target.Height <= 0)
            return null;
        double scale = Math.Min(1.0, Math.Min((double)target.Width / width, (double)target.Height / height));
        return new PixelSize(Math.Max(1, (int)Math.Floor(width * scale + 1e-9)), Math.Max(1, (int)Math.Floor(height * scale + 1e-9)));
    }
}

public enum PageState
{
    Loading,
    Ready,
    Unsupported,
    Unreadable,
}

public sealed class PageSlot
{
    internal PageSlot(int index) => Index = index;

    public int Index { get; }

    public PageState State { get; internal set; } = PageState.Loading;

    public DecodedPage? Image { get; internal set; }

    public string? Message { get; internal set; }

    internal PixelSize DecodedFor { get; set; }

    private int generation;

    internal int Generation
    {
        get => Volatile.Read(ref generation);
        set => Volatile.Write(ref generation, value);
    }
}

public sealed class PageImageCache : IDisposable
{
    private readonly Func<int, byte[]> readPage;
    private readonly IPageDecoder decoder;
    private readonly int pageCount;
    private readonly Dictionary<int, PageSlot> slots = new();
    private readonly SemaphoreSlim decodeLimit = new(1, 1);
    private PixelSize target;
    private bool disposed;

    public PageImageCache(int pageCount, Func<int, byte[]> readPage, IPageDecoder decoder)
    {
        this.pageCount = pageCount;
        this.readPage = readPage ?? throw new ArgumentNullException(nameof(readPage));
        this.decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
    }

    public event Action<PageSlot>? SlotChanged;

    public int CurrentIndex { get; private set; } = -1;

    public int DecodedCount => slots.Values.Count(s => s.Image is not null);

    public PageSlot? Get(int index) => slots.GetValueOrDefault(index);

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
                Load(slot, target);
            }
        }
        return slots[current];
    }

    public void RequestDetail(int index, PixelSize larger)
    {
        if (!slots.TryGetValue(index, out var slot) || slot.State != PageState.Ready)
            return;
        if (slot.DecodedFor.Width >= larger.Width && slot.DecodedFor.Height >= larger.Height)
            return;
        Load(slot, larger);
    }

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
            size = new PixelSize(1080, 1920);
        _ = Task.Run(async () =>
        {
            await decodeLimit.WaitAsync().ConfigureAwait(false);
            if (disposed || generation != slot.Generation)
            {
                decodeLimit.Release();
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
            }
            finally
            {
                decodeLimit.Release();
            }
            if (generation != slot.Generation)
            {
                image?.Dispose();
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
                    return;
                }
                else
                {
                    slot.State = state;
                    slot.Message = message;
                }
                SlotChanged?.Invoke(slot);
                old?.Dispose();
            });
        });
    }
}
