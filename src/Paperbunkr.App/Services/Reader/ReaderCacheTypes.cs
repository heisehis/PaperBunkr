using System;
using Avalonia.Media.Imaging;
using cYo.Common.ComponentModel;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;

namespace Paperbunkr.App.Services.Reader;

public enum PageTier
{
    Display,
    Thumbnail
}

public readonly record struct PageId(string Container, long ContainerStamp, int Index, PageTier Tier, int Variant = 0);

public readonly record struct StripBandId(string Container, long ContainerStamp, int PageIndex, int Band);

public sealed class ReaderBitmap : IDataSize, IDisposable
{
    public ReaderBitmap(AvaloniaBitmap bitmap)
    {
        Bitmap = bitmap ?? throw new ArgumentNullException(nameof(bitmap));
        var size = bitmap.PixelSize;
        DataSize = Math.Max(1, checked(size.Width * size.Height * 4));
    }

    public AvaloniaBitmap Bitmap { get; }

    public int DataSize { get; }

    public void Dispose() => Bitmap.Dispose();
}

public sealed class RawPageBytes : IDataSize
{
    public RawPageBytes(byte[] bytes)
    {
        Bytes = bytes ?? Array.Empty<byte>();
        DataSize = Math.Max(1, Bytes.Length);
    }

    public byte[] Bytes { get; }

    public int DataSize { get; }
}

public sealed class ReaderPageHandle : IDisposable
{
    private readonly IItemLock<ReaderBitmap> _lock;

    internal ReaderPageHandle(IItemLock<ReaderBitmap> itemLock)
    {
        _lock = itemLock;
    }

    public AvaloniaBitmap Bitmap => _lock.Item.Bitmap;

    public void Dispose() => _lock.Dispose();
}
