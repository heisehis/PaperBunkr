using System;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services.Reader;

public readonly record struct ScrollWindowHint(int VisibleMin, int VisibleMax, int Direction, bool SustainedScroll);

public interface IReaderPageSource : IPageImageDecoder
{
    int DecodedPageCount { get; }

    int ActivePageIndex { get; }

    void SetViewportWidth(int width);

    void SetVirtualizationWindow(int minIndex, int maxIndex);

    void SetVirtualizationWindow(int minIndex, int maxIndex, ScrollWindowHint hint);

    Bitmap? TryGetCachedPage(int pageIndex);

    event Action<int> BackgroundDecodeCompleted;

    Bitmap GetDetailPage(int pageIndex, PixelSize targetSize);

    void ReleaseDetail();

    void SuppressFringePrefetch(int milliseconds);

    void RequestPageSize(int pageIndex);

    event Action<int, PixelSize> PageSizeAvailable;

    Bitmap? TryGetCachedBand(int pageIndex, int band);

    void SetStripBandWindow(int pageIndex, int minBand, int maxBand, bool edgeOnly = false);

    bool IsKnownBandableStrip(int pageIndex);

    int BandHeight { get; }
}
