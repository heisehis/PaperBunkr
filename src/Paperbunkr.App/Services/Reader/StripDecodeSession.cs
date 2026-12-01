using System;
using Avalonia;
using SkiaSharp;

namespace Paperbunkr.App.Services.Reader;

internal sealed class StripDecodeSession : IDisposable
{
    private readonly SKCodec? _codec;
    private readonly SKImageInfo _fullImageInfo;
    private SKBitmap? _whole;
    private bool _faulted;

    private StripDecodeSession(SKCodec codec, SKImageInfo fullImageInfo)
    {
        _codec = codec;
        _fullImageInfo = fullImageInfo;
        PixelSize = new PixelSize(fullImageInfo.Width, fullImageInfo.Height);
    }

    private StripDecodeSession(SKBitmap whole)
    {
        _whole = whole;
        _fullImageInfo = whole.Info;
        PixelSize = new PixelSize(whole.Width, whole.Height);
    }

    public bool CanSeek => _codec is null;

    internal static bool IsProgressiveJpeg(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8)
        {
            return false;
        }

        int i = 2;
        while (i + 3 < bytes.Length)
        {
            if (bytes[i] != 0xFF)
            {
                i++;
                continue;
            }

            byte marker = bytes[i + 1];
            if (marker == 0xFF)
            {
                i++;
                continue;
            }

            if (marker is 0xC0 or 0xC1 or 0xC2)
            {
                return marker == 0xC2;
            }

            if (marker == 0xDA || marker == 0xD9)
            {
                return false;
            }

            if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
            {
                i += 2;
                continue;
            }

            int length = (bytes[i + 2] << 8) | bytes[i + 3];
            if (length < 2)
            {
                return false;
            }

            i += 2 + length;
        }

        return false;
    }

    internal static StripDecodeSession? TryCreateWhole(byte[] bytes, Action<Action> withLock)
    {
        SKBitmap? whole = null;
        try
        {
            withLock(() => whole = SKBitmap.Decode(bytes));
            if (whole is null || whole.Width <= 0 || whole.Height <= 0)
            {
                whole?.Dispose();
                return null;
            }

            return new StripDecodeSession(whole);
        }
        catch
        {
            whole?.Dispose();
            return null;
        }
    }

    public static StripDecodeSession? TryCreate(byte[] bytes, Action<Action> withLock)
    {
        if (IsProgressiveJpeg(bytes))
        {
            return TryCreateWhole(bytes, withLock);
        }

        SKCodec? codec = null;
        try
        {
            codec = SKCodec.Create(new SKMemoryStream(bytes));
            if (codec is null)
            {
                return null;
            }

            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0)
            {
                codec.Dispose();
                return null;
            }

            var fullImageInfo = new SKImageInfo(info.Width, info.Height, info.ColorType, info.AlphaType);

            bool started = false;
            withLock(() => started = codec.StartScanlineDecode(fullImageInfo) == SKCodecResult.Success);

            if (!started)
            {
                codec.Dispose();
                return null;
            }

            return new StripDecodeSession(codec, fullImageInfo);
        }
        catch
        {
            codec?.Dispose();
            return null;
        }
    }

    public PixelSize PixelSize { get; }

    public int NextUnreadRow { get; private set; }

    public SKBitmap? ReadBand(int bandStart, int bandHeightRows, Action<Action> withLock)
    {
        if (_codec is null)
        {
            return ReadBandFromWhole(bandStart, bandHeightRows, withLock);
        }

        if (bandStart < NextUnreadRow)
        {
            throw new InvalidOperationException(
                $"StripDecodeSession is forward-only: requested band start {bandStart} is behind the already-passed row {NextUnreadRow}. Open a fresh session instead.");
        }
        if (_faulted)
        {
            return null;
        }
        if (bandHeightRows <= 0 || bandStart >= PixelSize.Height)
        {
            return null;
        }

        int rowsAvailable = PixelSize.Height - bandStart;
        int rowsToRead = Math.Min(bandHeightRows, rowsAvailable);
        if (rowsToRead <= 0)
        {
            return null;
        }

        if (!SkipTo(bandStart, withLock))
        {
            return null;
        }

        var bandInfo = new SKImageInfo(PixelSize.Width, rowsToRead, _fullImageInfo.ColorType, _fullImageInfo.AlphaType);
        var bandBitmap = new SKBitmap(bandInfo);
        IntPtr basePixels = bandBitmap.GetPixels();
        int rowBytes = bandBitmap.RowBytes;

        int rowsRead = 0;
        while (rowsRead < rowsToRead)
        {
            int chunk = Math.Min(rowsToRead - rowsRead, ReaderImagePipeline.BandHeight);
            int rowsReadThisChunk = rowsRead;
            bool chunkOk = true;

            withLock(() =>
            {
                IntPtr dst = IntPtr.Add(basePixels, rowsReadThisChunk * rowBytes);
                int got = _codec!.GetScanlines(dst, chunk, rowBytes);
                if (got != chunk)
                {
                    chunkOk = false;
                    return;
                }
                NextUnreadRow += chunk;
            });

            if (!chunkOk)
            {
                _faulted = true;
                bandBitmap.Dispose();
                return null;
            }

            rowsRead += chunk;
        }

        return bandBitmap;
    }

    private SKBitmap? ReadBandFromWhole(int bandStart, int bandHeightRows, Action<Action> withLock)
    {
        if (bandHeightRows <= 0 || bandStart < 0 || bandStart >= PixelSize.Height)
        {
            return null;
        }

        int rows = Math.Min(bandHeightRows, PixelSize.Height - bandStart);
        SKBitmap? band = null;
        withLock(() =>
        {
            if (_whole is not { } whole)
            {
                return;
            }

            using var rowsView = new SKBitmap();
            if (whole.ExtractSubset(rowsView, new SKRectI(0, bandStart, PixelSize.Width, bandStart + rows)))
            {
                band = rowsView.Copy();
            }
        });
        return band;
    }

    private bool SkipTo(int targetRow, Action<Action> withLock)
    {
        int remaining = targetRow - NextUnreadRow;
        while (remaining > 0)
        {
            int chunk = Math.Min(remaining, ReaderImagePipeline.BandHeight);
            bool chunkOk = true;

            withLock(() =>
            {
                if (!_codec!.SkipScanlines(chunk))
                {
                    chunkOk = false;
                    return;
                }
                NextUnreadRow += chunk;
            });

            if (!chunkOk)
            {
                _faulted = true;
                return false;
            }

            remaining -= chunk;
        }
        return true;
    }

    public void Dispose()
    {
        _codec?.Dispose();
        _whole?.Dispose();
        _whole = null;
    }
}
