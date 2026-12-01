using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using cYo.Common.Collections;
using cYo.Common.ComponentModel;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using cYo.Projects.ComicRack.Engine.IO.Provider.Readers;
using cYo.Projects.ComicRack.Engine.IO.Provider.Readers.Archive;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;
using SkiaSharp;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;

namespace Paperbunkr.App.Services.Reader;

public sealed class ReaderImagePipeline : IReaderPageSource, IReaderPageProcessing
{
    private const int ThumbnailLongestEdge = 200;
    private const int BackFringe = 2;
    private const int MinForwardFringe = 2;
    private const int MaxForwardFringe = 6;

    private const double StripAspectThreshold = 3.0;

    internal const int BandHeight = 4096;

    private readonly ImageProvider _provider;
    private readonly ArchiveComicProvider? _archiveProvider;
    private readonly IComicAccessorSession? _session;
    private readonly ReaderMemoryBudget _budget;
    private readonly string _container;
    private readonly long _containerStamp;
    private readonly string?[] _entryNames;

    private long _reservedDetailBytes;
    private int _detailReservedForPage = -1;

    private readonly Cache<PageId, ReaderBitmap> _displayCache;
    private readonly Cache<PageId, ReaderBitmap> _thumbCache;

    private static readonly Cache<PageId, RawPageBytes> SharedRawCache = CreateSharedRawCache();

    private static Cache<PageId, RawPageBytes> CreateSharedRawCache()
    {
        long ram;
        try { ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes; } catch { ram = 8L << 30; }
        long cap = Math.Clamp(ram / 64, 16L << 20, 64L << 20);
        return new Cache<PageId, RawPageBytes>(int.MaxValue, 1) { SizeCapacity = cap, MinimalTimeInCache = 0 };
    }

    private readonly object _sync = new();

    private readonly object _readerLock = new();

    private readonly HashSet<PipelineRequest> _enqueued = new();
    private readonly HashSet<int> _window = new();

    private readonly Dictionary<int, bool> _stripVerdict = new();

    private readonly Dictionary<int, PixelSize> _knownPageSize = new();

    public event Action<int, PixelSize>? PageSizeAvailable;

    private enum RequestKind { WholePage, PageSize, Band }

    private readonly record struct PipelineRequest(RequestKind Kind, int PageIndex, int Band = 0);

    private readonly Channel<PipelineRequest> _highPriority = Channel.CreateUnbounded<PipelineRequest>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Channel<PipelineRequest> _lowPriority = Channel.CreateUnbounded<PipelineRequest>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _consumerLoop;

    private readonly Cache<StripBandId, ReaderBitmap> _bandCache;

    private readonly Dictionary<int, StripDecodeSessionEntry> _stripSessions = new();

    private readonly Dictionary<int, bool> _stripBandable = new();

    private sealed class StripDecodeSessionEntry
    {
        public StripDecodeSessionEntry(StripDecodeSession session)
        {
            Session = session;
        }

        public StripDecodeSession Session { get; }
        public readonly object Lock = new();
    }

    private readonly double[] _recentDecodeMs = new double[8];
    private int _decodeSamples;
    private int _forwardFringe = MinForwardFringe;

    private int _viewportWidth = int.MaxValue;
    private volatile int _activePageIndex = -1;

    internal Action<int>? OnBeforeBackgroundDecode { get; set; }

    internal Action<int>? OnBeforePageSizePeek { get; set; }

    public event Action<int>? BackgroundDecodeCompleted;

    private ReaderImagePipeline(ImageProvider provider, IComicAccessorSession? session, ReaderMemoryBudget budget, long? containerStampOverride = null)
    {
        _provider = provider;
        _archiveProvider = provider as ArchiveComicProvider;
        _session = session;
        _budget = budget;
        _container = provider.Source ?? string.Empty;

        try
        {
            var fi = new FileInfo(_container);
            _containerStamp = fi.Exists ? fi.LastWriteTimeUtc.Ticks ^ fi.Length : 0;
        }
        catch
        {
            _containerStamp = 0;
        }

        if (containerStampOverride is long stamp)
        {
            _containerStamp = stamp;
        }

        bool pdfSession = _session is not null && _archiveProvider is null;
        _entryNames = new string?[provider.Count];
        for (int i = 0; i < _entryNames.Length; i++)
        {
            _entryNames[i] = _archiveProvider?.GetFile(i)?.Name ?? (pdfSession ? i.ToString() : null);
        }

        _displayCache = MakeCache<ReaderBitmap>(budget.DisplayBytes);
        _thumbCache = MakeCache<ReaderBitmap>(budget.ThumbnailBytes);
        _bandCache = new Cache<StripBandId, ReaderBitmap>(itemCapacity: int.MaxValue, sizeCapacity: 1)
        {
            SizeCapacity = Math.Max(1, budget.BandBytes),
            MinimalTimeInCache = 0
        };

        _displayCache.ItemRemoved += (_, e) => QueueForDispose(e.Item);
        _thumbCache.ItemRemoved += (_, e) => QueueForDispose(e.Item);
        _bandCache.ItemRemoved += (_, e) => QueueForDispose(e.Item);

        _consumerLoop = Task.Run(RunConsumerLoopAsync);

        _disposeSweep = new System.Threading.Timer(_ => DrainPendingDispose(), null, 2000, 2000);

        _fringeTimer = new System.Threading.Timer(_ => { try { RecomputeFringe(); } catch { } }, null,
            System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
    }

    private const long DisposeGraceMs = 4000;
    private readonly Queue<(ReaderBitmap Bitmap, long Tick)> _pendingDispose = new();
    private readonly System.Threading.Timer _disposeSweep;

    private void QueueForDispose(ReaderBitmap? bitmap)
    {
        if (bitmap is null)
        {
            return;
        }
        lock (_pendingDispose)
        {
            _pendingDispose.Enqueue((bitmap, Environment.TickCount64));
        }
    }

    private void DrainPendingDispose(bool all = false)
    {
        long now = Environment.TickCount64;
        while (true)
        {
            ReaderBitmap? due = null;
            lock (_pendingDispose)
            {
                if (_pendingDispose.Count > 0 && (all || now - _pendingDispose.Peek().Tick >= DisposeGraceMs))
                {
                    due = _pendingDispose.Dequeue().Bitmap;
                }
            }
            if (due is null)
            {
                break;
            }
            try { due.Dispose(); } catch { }
        }
    }

    private static Cache<PageId, T> MakeCache<T>(long sizeBytes) where T : class =>
        new(itemCapacity: int.MaxValue, sizeCapacity: 1)
        {
            SizeCapacity = Math.Max(1, sizeBytes),
            MinimalTimeInCache = 0
        };

    public static ReaderImagePipeline? TryOpen(string filePath, int? userMemoryLimitMb = null)
    {
        var provider = PageDecodeCore.TryOpenProvider(filePath);
        if (provider is null)
        {
            return null;
        }

        IComicAccessorSession? session = null;
        try
        {
            session = (provider as ArchiveComicProvider)?.TryOpenReaderSession()
                      ?? (provider as cYo.Projects.ComicRack.Engine.IO.Provider.Readers.PdfComicProvider)?.TryOpenReaderSession();
        }
        catch
        {
            session = null;
        }

        return new ReaderImagePipeline(provider, session, ReaderMemoryBudget.Resolve(userMemoryLimitMb));
    }

    internal static ReaderImagePipeline OpenProvider(ImageProvider provider, IComicAccessorSession? session, int? userMemoryLimitMb = null) =>
        new(provider, session, ReaderMemoryBudget.Resolve(userMemoryLimitMb), containerStampOverride: NextOpenStamp());

    private static long s_openStamp = DateTime.UtcNow.Ticks;

    private static long NextOpenStamp() => Interlocked.Increment(ref s_openStamp);

    public int PageCount => _provider.Count;

    public int DecodedPageCount
    {
        get { lock (_sync) { return _displayCache.Count; } }
    }

    internal long DecodedBandBytes
    {
        get { lock (_sync) { return _bandCache.Size; } }
    }

    public int ActivePageIndex => _activePageIndex;

    public bool HasSession => _session is not null;

    public void SetViewportWidth(int width) => _viewportWidth = Math.Max(1, width);

    internal int ViewportWidth => _viewportWidth;

    private PageId DisplayId(int index) => new(_container, _containerStamp, index, PageTier.Display, PageVariant(index));
    private PageId ThumbId(int index) => new(_container, _containerStamp, index, PageTier.Thumbnail);

    private PageId RawId(int index) => new(_container, _containerStamp, index, PageTier.Display);

    private volatile PageProcessingSettings _processingSettings = PageProcessingSettings.Off;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(int Index, int Variant), PageProcessingResult> _processed = new();

    private sealed record PageProcessingSettings(PageProcessingOptions Options, IReadOnlyDictionary<int, PageCropMode> CropOverrides)
    {
        public static readonly PageProcessingSettings Off = new(PageProcessingOptions.None, new Dictionary<int, PageCropMode>());
    }

    public PageProcessingOptions Processing => _processingSettings.Options;

    public void SetProcessing(PageProcessingOptions options, IReadOnlyDictionary<int, PageCropMode>? cropOverrides)
    {
        _processingSettings = new PageProcessingSettings(options, cropOverrides is null ? new Dictionary<int, PageCropMode>() : new Dictionary<int, PageCropMode>(cropOverrides));
        _processed.Clear();

        lock (_sync)
        {
            foreach (var key in _displayCache.GetKeys())
            {
                if (key.Variant != PageVariant(key.Index))
                {
                    _displayCache.RemoveItem(key);
                }
            }
        }
    }

    public PageCropRect? DetectCrop(int pageIndex)
    {
        byte[]? bytes = ReadRawBytes(pageIndex);
        using AvaloniaBitmap decoded = PageDecodeCore.TryDecodeBytes(bytes) ?? PageDecodeCore.Decode(_provider, pageIndex);
        using var image = SkiaBitmapConverter.ToSkImage(decoded);
        using var page = SKBitmap.FromImage(image);
        return page is null ? null : PageCropDetector.Detect(PageLumaGrid.From(page));
    }

    private bool CropsPage(int index)
    {
        var settings = _processingSettings;
        return settings.CropOverrides.TryGetValue(index, out var mode) && mode != PageCropMode.Auto
            ? mode == PageCropMode.Always
            : settings.Options.AutoCrop;
    }

    internal int PageVariant(int index) => (_processingSettings.Options.AutoLevels ? 1 : 0) | (CropsPage(index) ? 2 : 0);

    private AvaloniaBitmap ProcessDecoded(AvaloniaBitmap decoded, int index)
    {
        int variant = PageVariant(index);
        if (variant == 0 || IsStrip(index))
        {
            return decoded;
        }

        try
        {
            using var image = SkiaBitmapConverter.ToSkImage(decoded);
            using var page = SKBitmap.FromImage(image);
            if (page is null)
            {
                return decoded;
            }

            var settings = _processingSettings;
            if (!_processed.TryGetValue((index, variant), out var result))
            {
                result = PageImageProcessor.Analyze(page, settings.Options.AutoLevels, CropsPage(index));
                _processed[(index, variant)] = result;
            }

            if (result.IsNothing)
            {
                return decoded;
            }

            using var processed = PageImageProcessor.Apply(page, result);
            return SkiaBitmapConverter.ToImmutableBitmap(processed);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return decoded;
        }
    }

    private byte[]? ReadRawBytes(int index)
    {
        var id = RawId(index);
        using (var cached = SharedRawCache.LockItem(id, (Func<PageId, RawPageBytes>)null!))
        {
            if (cached?.Item is { } hit)
            {
                return hit.Bytes;
            }
        }

        byte[]? bytes = null;
        try
        {
            string? name = index >= 0 && index < _entryNames.Length ? _entryNames[index] : null;

            lock (_readerLock)
            {
                if (_session is not null && name is not null && !NeedsEngineConversion(name))
                {
                    bytes = _session.ReadEntryBytes(name);
                    if (bytes is not null)
                    {
                        Stats.RecordSessionRead();
                    }
                }

                if (bytes is null)
                {
                    bytes = _provider.GetByteImage(index);
                    Stats.RecordArchiveRead();
                }
            }
        }
        catch
        {
            bytes = null;
        }

        if (bytes is { Length: > 0 })
        {
            var captured = bytes;
            using (SharedRawCache.LockItem(id, _ => new RawPageBytes(captured))) { }
        }
        return bytes;
    }

    private ReaderBitmap DecodeDisplayTier(int index)
    {
        var sw = Stopwatch.StartNew();

        byte[]? bytes = ReadRawBytes(index);

        AvaloniaBitmap decoded = PageDecodeCore.TryDecodeBytes(bytes)
                                 ?? PageDecodeCore.Decode(_provider, index);

        var processed = ProcessDecoded(decoded, index);
        if (!ReferenceEquals(processed, decoded))
        {
            decoded.Dispose();
            decoded = processed;
        }

        AvaloniaBitmap display = Downsample(decoded, _viewportWidth);
        if (!ReferenceEquals(display, decoded))
        {
            decoded.Dispose();
        }

        sw.Stop();
        RecordDecodeMs(sw.Elapsed.TotalMilliseconds);
        return new ReaderBitmap(display);
    }

    private static readonly string[] EngineConvertExtensions =
        { ".webp", ".heic", ".heif", ".avif", ".jp2", ".j2k", ".jxl", ".djvu", ".djv" };

    private static bool NeedsEngineConversion(string entryName)
    {
        int dot = entryName.LastIndexOf('.');
        if (dot < 0)
        {
            return false;
        }
        var ext = entryName.Substring(dot);
        foreach (var e in EngineConvertExtensions)
        {
            if (string.Equals(ext, e, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static AvaloniaBitmap Downsample(AvaloniaBitmap native, int targetWidth)
    {
        var size = native.PixelSize;
        if (targetWidth <= 0 || size.Width <= targetWidth)
        {
            return native;
        }

        double scale = (double)targetWidth / size.Width;
        var target = new PixelSize(targetWidth, Math.Max(1, (int)Math.Round(size.Height * scale)));
        return native.CreateScaledBitmap(target, BitmapInterpolationMode.HighQuality);
    }

    internal PixelSize? PeekPageSize(int pageIndex)
    {
        byte[]? bytes = ReadRawBytes(pageIndex);
        if (bytes is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            using var codec = SKCodec.Create(new SKMemoryStream(bytes));
            if (codec is null)
            {
                return null;
            }
            var info = codec.Info;
            return info.Width > 0 && info.Height > 0 ? new PixelSize(info.Width, info.Height) : null;
        }
        catch
        {
            return null;
        }
    }

    internal bool IsStrip(int pageIndex)
    {
        lock (_sync)
        {
            if (_stripVerdict.TryGetValue(pageIndex, out bool cached))
            {
                return cached;
            }
        }

        var size = PeekPageSize(pageIndex);
        bool verdict = size is { Width: > 0 } s && s.Height / (double)s.Width > StripAspectThreshold;

        lock (_sync)
        {
            _stripVerdict[pageIndex] = verdict;
        }

        if (verdict)
        {
            EnsureBandCapacity(size!.Value.Width);
        }

        return verdict;
    }

    private void EnsureBandCapacity(int stripWidth)
    {
        long needed = _budget.BandBytesFor(stripWidth, BandHeight);
        lock (_sync)
        {
            if (needed > _bandCache.SizeCapacity)
            {
                _bandCache.SizeCapacity = needed;
            }
        }
    }

    internal long BandCacheCapacity
    {
        get { lock (_sync) { return _bandCache.SizeCapacity; } }
    }

    private void RecordDecodeMs(double ms)
    {
        lock (_sync)
        {
            _recentDecodeMs[_decodeSamples % _recentDecodeMs.Length] = ms;
            _decodeSamples++;
            int n = Math.Min(_decodeSamples, _recentDecodeMs.Length);
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                sum += _recentDecodeMs[i];
            }
            double avg = sum / n;
            _forwardFringe = avg switch
            {
                < 15 => MaxForwardFringe,
                < 40 => 4,
                _ => MinForwardFringe
            };
        }
    }

    public AvaloniaBitmap GetPage(int pageIndex)
    {
        var id = DisplayId(pageIndex);
        var hit = PeekBitmap(_displayCache, id);
        if (hit is not null)
        {
            Stats.RecordCacheHit();
            return hit;
        }

        Stats.RecordCacheMiss();
        Stats.RecordSynchronousDecode();
        ReaderBitmap decoded = DecodeDisplayTier(pageIndex);
        return StoreBitmap(_displayCache, id, decoded);
    }

    public AvaloniaBitmap GetThumbnail(int pageIndex)
    {
        var id = ThumbId(pageIndex);
        var hit = PeekBitmap(_thumbCache, id);
        if (hit is not null)
        {
            return hit;
        }

        using AvaloniaBitmap full = PageDecodeCore.Decode(_provider, pageIndex);
        var size = full.PixelSize;
        int longest = Math.Max(size.Width, size.Height);
        double scale = longest > 0 ? Math.Min(1.0, (double)ThumbnailLongestEdge / longest) : 1.0;
        var target = new PixelSize(
            Math.Max(1, (int)Math.Round(size.Width * scale)),
            Math.Max(1, (int)Math.Round(size.Height * scale)));
        var thumb = new ReaderBitmap(full.CreateScaledBitmap(target, BitmapInterpolationMode.HighQuality));
        return StoreBitmap(_thumbCache, id, thumb);
    }

    public AvaloniaBitmap GetDetailPage(int pageIndex, PixelSize targetSize)
    {
        ReserveDetailBudget(pageIndex, targetSize);

        byte[]? bytes = ReadRawBytes(pageIndex);
        using AvaloniaBitmap decodedNative = PageDecodeCore.TryDecodeBytes(bytes) ?? PageDecodeCore.Decode(_provider, pageIndex);
        var native = ProcessDecoded(decodedNative, pageIndex);
        try
        {
            return native.CreateScaledBitmap(targetSize, BitmapInterpolationMode.HighQuality);
        }
        finally
        {
            if (!ReferenceEquals(native, decodedNative))
            {
                native.Dispose();
            }
        }
    }

    public void ReleaseDetail() => ReleaseDetailBudget();

    private void ReserveDetailBudget(int pageIndex, PixelSize targetSize)
    {
        ReleaseDetailBudget();

        long reserve;
        try { reserve = checked((long)targetSize.Width * targetSize.Height * 4); }
        catch (OverflowException) { reserve = _budget.DisplayBytes; }
        if (reserve <= 0)
        {
            return;
        }

        lock (_sync)
        {
            IItemLock<ReaderBitmap>? pin = pageIndex >= 0
                ? _displayCache.LockItem(DisplayId(pageIndex), (Func<PageId, ReaderBitmap>)null!)
                : null;
            try
            {
                _displayCache.SizeCapacity = Math.Max(1L, _budget.DisplayBytes - reserve);
            }
            finally
            {
                pin?.Dispose();
            }
            _reservedDetailBytes = reserve;
            _detailReservedForPage = pageIndex;
        }
    }

    private void ReleaseDetailBudget()
    {
        lock (_sync)
        {
            if (_reservedDetailBytes <= 0)
            {
                return;
            }
            _reservedDetailBytes = 0;
            _detailReservedForPage = -1;
            _displayCache.SizeCapacity = Math.Max(1L, _budget.DisplayBytes);
        }
    }

    internal bool RecordStats { get; set; } = true;

    private static readonly ReaderPerfStats DiscardedStats = new();

    private ReaderPerfStats Stats => RecordStats ? ReaderPerfStats.Current : DiscardedStats;

    private readonly HashSet<int> _lookedUp = new();

    private readonly Dictionary<int, long> _windowEntryTimestamps = new();

    private void PruneMetricState(int low, int high)
    {
        _lookedUp.RemoveWhere(i => i < low || i > high);
        if (_windowEntryTimestamps.Count > 0)
        {
            foreach (int page in _windowEntryTimestamps.Keys.Where(i => i < low || i > high).ToList())
            {
                _windowEntryTimestamps.Remove(page);
            }
        }
    }

    public AvaloniaBitmap? TryGetCachedPage(int pageIndex)
    {
        var hit = PeekBitmap(_displayCache, DisplayId(pageIndex));
        bool first;
        lock (_sync) { first = _lookedUp.Add(pageIndex); }
        if (first)
        {
            if (hit is not null)
            {
                Stats.RecordCacheHit();
            }
            else
            {
                Stats.RecordCacheMiss();
            }
        }
        return hit;
    }

    public AvaloniaBitmap? TryGetCachedBand(int pageIndex, int band)
    {
        var id = new StripBandId(_container, _containerStamp, pageIndex, band);
        lock (_sync)
        {
            var lease = _bandCache.LockItem(id, (Func<StripBandId, ReaderBitmap>)null!);
            if (lease is null)
            {
                return null;
            }
            using (lease)
            {
                return lease.Item.Bitmap;
            }
        }
    }

    private AvaloniaBitmap? PeekBitmap(Cache<PageId, ReaderBitmap> cache, PageId id)
    {
        lock (_sync)
        {
            var lease = cache.LockItem(id, (Func<PageId, ReaderBitmap>)null!);
            if (lease is null)
            {
                return null;
            }
            using (lease)
            {
                return lease.Item.Bitmap;
            }
        }
    }

    private AvaloniaBitmap StoreBitmap(Cache<PageId, ReaderBitmap> cache, PageId id, ReaderBitmap decoded)
    {
        lock (_sync)
        {
            var stored = cache.LockItem(id, _ => decoded);
            if (stored is null)
            {
                return decoded.Bitmap;
            }
            using (stored)
            {
                if (!ReferenceEquals(stored.Item, decoded))
                {
                    decoded.Dispose();
                }
                return stored.Item.Bitmap;
            }
        }
    }

    private const int FringeDebounceMs = 30;
    private int _pendingMin = -1;
    private int _pendingMax = -1;
    private readonly System.Threading.Timer _fringeTimer;

    private long _fringeSuppressedUntilTick;

    public void SuppressFringePrefetch(int milliseconds)
    {
        if (milliseconds <= 0)
        {
            return;
        }
        _fringeSuppressedUntilTick = Environment.TickCount64 + milliseconds;
        _fringeTimer.Change(milliseconds + 10, System.Threading.Timeout.Infinite);
    }

    internal Action? OnFringeRecomputed { get; set; }

    private const int FringeThrottleMs = 100;

    private int _fringeThrottleArmed;

    private const int ScrollLookAheadExtra = 1;

    public void SetVirtualizationWindow(int minIndex, int maxIndex) => SetVirtualizationWindowCore(minIndex, maxIndex, null);

    public void SetVirtualizationWindow(int minIndex, int maxIndex, ScrollWindowHint hint) => SetVirtualizationWindowCore(minIndex, maxIndex, hint);

    internal static IReadOnlyList<int> OrderWindow(int minIndex, int maxIndex, int pageCount, ScrollWindowHint? hint)
    {
        var order = new List<int>();
        if (hint is not { } h)
        {
            for (int i = minIndex; i <= maxIndex; i++)
            {
                order.Add(i);
            }

            return order;
        }

        int visibleMin = Math.Clamp(h.VisibleMin, minIndex, maxIndex);
        int visibleMax = Math.Clamp(h.VisibleMax, visibleMin, maxIndex);
        double centre = (visibleMin + visibleMax) / 2.0;
        int direction = Math.Sign(h.Direction);

        var visible = new List<int>();
        for (int i = visibleMin; i <= visibleMax; i++)
        {
            visible.Add(i);
        }

        visible.Sort((a, b) =>
        {
            int byDistance = Math.Abs(a - centre).CompareTo(Math.Abs(b - centre));
            return byDistance != 0 ? byDistance : direction >= 0 ? a.CompareTo(b) : b.CompareTo(a);
        });
        order.AddRange(visible);

        var ahead = new List<int>();
        var behind = new List<int>();
        if (direction >= 0)
        {
            for (int i = visibleMax + 1; i <= maxIndex; i++) { ahead.Add(i); }
            for (int i = visibleMin - 1; i >= minIndex; i--) { behind.Add(i); }
            if (direction > 0)
            {
                for (int extra = 1; extra <= ScrollLookAheadExtra && maxIndex + extra < pageCount; extra++) { ahead.Add(maxIndex + extra); }
            }
        }
        else
        {
            for (int i = visibleMin - 1; i >= minIndex; i--) { ahead.Add(i); }
            for (int i = visibleMax + 1; i <= maxIndex; i++) { behind.Add(i); }
            for (int extra = 1; extra <= ScrollLookAheadExtra && minIndex - extra >= 0; extra++) { ahead.Add(minIndex - extra); }
        }

        order.AddRange(ahead);
        order.AddRange(behind);
        return order;
    }

    private void SetVirtualizationWindowCore(int minIndex, int maxIndex, ScrollWindowHint? hint)
    {
        minIndex = Math.Max(0, minIndex);
        maxIndex = Math.Min(PageCount - 1, maxIndex);
        if (maxIndex < minIndex)
        {
            return;
        }

        _activePageIndex = (minIndex + maxIndex) / 2;

        int reservedFor;
        lock (_sync) { reservedFor = _detailReservedForPage; }
        if (reservedFor >= 0 && reservedFor != _activePageIndex)
        {
            ReleaseDetailBudget();
        }

        int safeMin = Math.Max(0, minIndex - BackFringe);
        int safeMax = Math.Min(PageCount - 1, maxIndex + MaxForwardFringe);

        DrainPendingDispose();

        lock (_sync)
        {
            _pendingMin = minIndex;
            _pendingMax = maxIndex;

            foreach (var key in _displayCache.GetKeys())
            {
                if (key.Index < safeMin || key.Index > safeMax)
                {
                    _displayCache.RemoveItem(key);
                }
            }
            EvictStripSessionsAndBandsOutside(safeMin, safeMax);
            PruneMetricState(safeMin, safeMax);

            long enteredAt = Stopwatch.GetTimestamp();
            for (int i = minIndex; i <= maxIndex; i++)
            {
                _windowEntryTimestamps.TryAdd(i, enteredAt);
            }

            for (int i = safeMin; i <= safeMax; i++)
            {
                _window.Add(i);
            }
            _enqueued.RemoveWhere(r => r.PageIndex < safeMin || r.PageIndex > safeMax);
        }

        foreach (int i in OrderWindow(minIndex, maxIndex, PageCount, hint))
        {
            if (!ShouldRouteAsStrip(i))
            {
                TryEnqueue(new PipelineRequest(RequestKind.WholePage, i), _highPriority);
            }

            bool sizeKnown;
            lock (_sync) { sizeKnown = _knownPageSize.ContainsKey(i); }
            if (!sizeKnown)
            {
                TryEnqueue(new PipelineRequest(RequestKind.PageSize, i), _highPriority);
            }
        }

        if (hint is { SustainedScroll: true })
        {
            if (System.Threading.Interlocked.Exchange(ref _fringeThrottleArmed, 1) == 0)
            {
                _fringeTimer.Change(FringeThrottleMs, System.Threading.Timeout.Infinite);
            }
        }
        else
        {
            _fringeTimer.Change(FringeDebounceMs, System.Threading.Timeout.Infinite);
        }
    }

    private bool ShouldRouteAsStrip(int pageIndex)
    {
        lock (_sync)
        {
            return _stripVerdict.TryGetValue(pageIndex, out bool isStrip) && isStrip
                   && !(_stripBandable.TryGetValue(pageIndex, out bool bandable) && !bandable);
        }
    }

    private void EvictStripSessionsAndBandsOutside(int safeMin, int safeMax)
    {
        List<int>? stalePages = null;
        foreach (var pageIndex in _stripSessions.Keys)
        {
            if (pageIndex < safeMin || pageIndex > safeMax)
            {
                (stalePages ??= new List<int>()).Add(pageIndex);
            }
        }
        if (stalePages is not null)
        {
            foreach (var pageIndex in stalePages)
            {
                var entry = _stripSessions[pageIndex];
                _stripSessions.Remove(pageIndex);
                lock (entry.Lock) { entry.Session.Dispose(); }
            }
        }

        foreach (var key in _bandCache.GetKeys())
        {
            if (key.PageIndex < safeMin || key.PageIndex > safeMax)
            {
                _bandCache.RemoveItem(key);
            }
        }
    }

    private void RecomputeFringe()
    {
        if (_cts.IsCancellationRequested)
        {
            return;
        }

        long suppressedFor = _fringeSuppressedUntilTick - Environment.TickCount64;
        if (suppressedFor > 0)
        {
            _fringeTimer.Change((int)Math.Min(suppressedFor + 10, 2000), System.Threading.Timeout.Infinite);
            return;
        }

        System.Threading.Interlocked.Exchange(ref _fringeThrottleArmed, 0);
        DrainPendingDispose();

        int minIndex, maxIndex, fringeMin, fringeMax;
        lock (_sync)
        {
            minIndex = _pendingMin;
            maxIndex = _pendingMax;
            if (minIndex < 0 || maxIndex < 0)
            {
                return;
            }

            fringeMin = Math.Max(0, minIndex - BackFringe);
            fringeMax = Math.Min(PageCount - 1, maxIndex + _forwardFringe);

            foreach (var key in _displayCache.GetKeys())
            {
                if (key.Index < fringeMin || key.Index > fringeMax)
                {
                    _displayCache.RemoveItem(key);
                }
            }
            EvictStripSessionsAndBandsOutside(fringeMin, fringeMax);
            PruneMetricState(fringeMin, fringeMax);

            _window.Clear();
            for (int i = fringeMin; i <= fringeMax; i++)
            {
                _window.Add(i);
            }
            _enqueued.RemoveWhere(r => r.PageIndex < fringeMin || r.PageIndex > fringeMax);
        }

        for (int i = fringeMin; i < minIndex; i++)
        {
            if (!ShouldRouteAsStrip(i))
            {
                TryEnqueue(new PipelineRequest(RequestKind.WholePage, i), _lowPriority);
            }
        }
        for (int i = maxIndex + 1; i <= fringeMax; i++)
        {
            if (!ShouldRouteAsStrip(i))
            {
                TryEnqueue(new PipelineRequest(RequestKind.WholePage, i), _lowPriority);
            }
        }

        for (int i = fringeMin; i <= fringeMax; i++)
        {
            bool sizeKnown;
            lock (_sync) { sizeKnown = _knownPageSize.ContainsKey(i); }
            if (!sizeKnown)
            {
                TryEnqueue(new PipelineRequest(RequestKind.PageSize, i), _lowPriority);
            }
        }

        OnFringeRecomputed?.Invoke();
    }

    private void TryEnqueue(PipelineRequest request, Channel<PipelineRequest> channel)
    {
        lock (_sync)
        {
            if (_enqueued.Contains(request))
            {
                return;
            }
            switch (request.Kind)
            {
                case RequestKind.WholePage when _displayCache.IsCached(DisplayId(request.PageIndex)):
                case RequestKind.PageSize when _knownPageSize.ContainsKey(request.PageIndex):
                case RequestKind.Band when _bandCache.IsCached(new StripBandId(_container, _containerStamp, request.PageIndex, request.Band)):
                    return;
            }
            _enqueued.Add(request);
        }
        channel.Writer.TryWrite(request);
    }

    public void RequestPageSize(int pageIndex)
    {
        if (pageIndex < 0 || pageIndex >= PageCount)
        {
            return;
        }
        TryEnqueue(new PipelineRequest(RequestKind.PageSize, pageIndex), _highPriority);
    }

    public void SetStripBandWindow(int pageIndex, int minBand, int maxBand, bool edgeOnly = false)
    {
        if (pageIndex < 0 || pageIndex >= PageCount || maxBand < minBand)
        {
            return;
        }

        bool inWindow;
        lock (_sync) { inWindow = _window.Contains(pageIndex); }
        if (!inWindow)
        {
            return;
        }

        var plan = edgeOnly ? StripBandPlan.EdgeOnly(minBand, maxBand) : StripBandPlan.For(minBand, maxBand, _forwardFringe - MinForwardFringe);
        int decodeMin = plan.DecodeMin;
        int decodeMax = plan.DecodeMax;
        int prefetchMin = plan.PrefetchMin;
        int prefetchMax = plan.PrefetchMax;
        int evictMin = plan.KeepMin;
        int evictMax = plan.KeepMax;

        lock (_sync)
        {
            foreach (var key in _bandCache.GetKeys())
            {
                if (key.PageIndex == pageIndex && (key.Band < evictMin || key.Band > evictMax))
                {
                    _bandCache.RemoveItem(key);
                }
            }
            _enqueued.RemoveWhere(r => r.Kind == RequestKind.Band && r.PageIndex == pageIndex && (r.Band < evictMin || r.Band > evictMax));
        }

        for (int b = decodeMin; b <= decodeMax; b++)
        {
            TryEnqueue(new PipelineRequest(RequestKind.Band, pageIndex, b), _highPriority);
        }
        for (int b = prefetchMin; b < decodeMin; b++)
        {
            TryEnqueue(new PipelineRequest(RequestKind.Band, pageIndex, b), _lowPriority);
        }
        for (int b = decodeMax + 1; b <= prefetchMax; b++)
        {
            TryEnqueue(new PipelineRequest(RequestKind.Band, pageIndex, b), _lowPriority);
        }
    }

    public bool IsKnownBandableStrip(int pageIndex) => ShouldRouteAsStrip(pageIndex);

    int IReaderPageSource.BandHeight => BandHeight;

    private async Task RunConsumerLoopAsync()
    {
        var token = _cts.Token;
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (_highPriority.Reader.TryRead(out var high))
                {
                    ProcessQueuedRequest(high);
                    continue;
                }
                if (_lowPriority.Reader.TryRead(out var low))
                {
                    ProcessQueuedRequest(low);
                    continue;
                }

                var hi = _highPriority.Reader.WaitToReadAsync(token).AsTask();
                var lo = _lowPriority.Reader.WaitToReadAsync(token).AsTask();
                await Task.WhenAny(hi, lo).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }

    private void ProcessQueuedRequest(PipelineRequest request)
    {
        switch (request.Kind)
        {
            case RequestKind.WholePage:
                ProcessQueuedPage(request.PageIndex);
                break;
            case RequestKind.PageSize:
                ProcessPageSizeRequest(request.PageIndex);
                break;
            case RequestKind.Band:
                ProcessBandRequest(request.PageIndex, request.Band);
                break;
        }
    }

    private void ProcessPageSizeRequest(int pageIndex)
    {
        lock (_sync)
        {
            _enqueued.Remove(new PipelineRequest(RequestKind.PageSize, pageIndex));
            if (!_window.Contains(pageIndex) || _knownPageSize.ContainsKey(pageIndex))
            {
                return;
            }
        }

        OnBeforePageSizePeek?.Invoke(pageIndex);
        var size = PeekPageSize(pageIndex);
        if (size is not { } resolved)
        {
            return;
        }

        bool isStrip = resolved.Height / (double)resolved.Width > StripAspectThreshold;
        if (isStrip)
        {
            EnsureBandCapacity(resolved.Width);
        }

        lock (_sync)
        {
            if (!_window.Contains(pageIndex))
            {
                return;
            }
            _knownPageSize[pageIndex] = resolved;
            _stripVerdict[pageIndex] = isStrip;
        }

        try { PageSizeAvailable?.Invoke(pageIndex, resolved); } catch { }
    }

    private StripDecodeSessionEntry? GetOrCreateStripSession(int pageIndex)
    {
        lock (_sync)
        {
            if (_stripSessions.TryGetValue(pageIndex, out var existing))
            {
                return existing;
            }
            if (_stripBandable.TryGetValue(pageIndex, out bool knownBandable) && !knownBandable)
            {
                return null;
            }
        }

        byte[]? bytes = ReadRawBytes(pageIndex);
        if (bytes is not { Length: > 0 })
        {
            lock (_sync) { _stripBandable[pageIndex] = false; }
            return null;
        }

        var sessionLock = new object();
        var session = StripDecodeSession.TryCreate(bytes, action => { lock (sessionLock) { action(); } });

        if (session is null)
        {
            lock (_sync) { _stripBandable[pageIndex] = false; }
            return null;
        }

        var entry = new StripDecodeSessionEntry(session);
        lock (_sync)
        {
            if (_stripSessions.TryGetValue(pageIndex, out var already))
            {
                session.Dispose();
                return already;
            }
            _stripSessions[pageIndex] = entry;
            _stripBandable[pageIndex] = true;
            return entry;
        }
    }

    private void ProcessBandRequest(int pageIndex, int band)
    {
        var bandId = new StripBandId(_container, _containerStamp, pageIndex, band);
        lock (_sync)
        {
            _enqueued.Remove(new PipelineRequest(RequestKind.Band, pageIndex, band));
            if (!_window.Contains(pageIndex) || _bandCache.IsCached(bandId))
            {
                return;
            }
        }

        DrainPendingDispose();
        OnBeforeBackgroundDecode?.Invoke(pageIndex);
        Stats.RecordBackgroundDecode();

        var entry = GetOrCreateStripSession(pageIndex);
        if (entry is null)
        {
            ProcessQueuedPage(pageIndex);
            return;
        }

        int bandStart = band * BandHeight;

        bool needsReopen;
        lock (entry.Lock) { needsReopen = bandStart < entry.Session.NextUnreadRow; }

        if (needsReopen)
        {
            lock (_sync) { _stripSessions.Remove(pageIndex); }
            lock (entry.Lock) { entry.Session.Dispose(); }
            entry = GetOrCreateStripSession(pageIndex);
            if (entry is null)
            {
                ProcessQueuedPage(pageIndex);
                return;
            }
        }

        var currentEntry = entry;
        SKBitmap? skBand;
        try
        {
            skBand = currentEntry.Session.ReadBand(bandStart, BandHeight, action => { lock (currentEntry.Lock) { action(); } });
        }
        catch (InvalidOperationException)
        {
            skBand = null;
        }

        if (skBand is null)
        {
            return;
        }

        AvaloniaBitmap converted;
        try
        {
            converted = SkiaBitmapConverter.ToImmutableBitmap(skBand);
        }
        finally
        {
            skBand.Dispose();
        }

        var decoded = new ReaderBitmap(converted);

        bool landed;
        lock (_sync)
        {
            if (!_window.Contains(pageIndex))
            {
                decoded.Dispose();
                return;
            }
            var stored = _bandCache.LockItem(bandId, _ => decoded);
            landed = stored is not null;
            if (stored is not null)
            {
                using (stored)
                {
                    if (!ReferenceEquals(stored.Item, decoded))
                    {
                        decoded.Dispose();
                    }
                }
            }
            else
            {
                decoded.Dispose();
            }
        }

        if (landed)
        {
            try { BackgroundDecodeCompleted?.Invoke(pageIndex); } catch { }
        }
    }

    private bool LearnsItIsABandableStrip(int pageIndex)
    {
        bool? verdict;
        lock (_sync)
        {
            if (_stripBandable.TryGetValue(pageIndex, out bool bandable) && !bandable)
            {
                return false;
            }

            verdict = _stripVerdict.TryGetValue(pageIndex, out bool known) ? known : null;
        }

        if (verdict == false)
        {
            return false;
        }

        byte[]? bytes = ReadRawBytes(pageIndex);
        if (bytes is not { Length: > 3 } || bytes[0] != 0xFF || bytes[1] != 0xD8)
        {
            return false;
        }

        if (verdict == true)
        {
            return true;
        }

        if (PeekPageSize(pageIndex) is not { } size)
        {
            return false;
        }

        bool isStrip = size.Height / (double)size.Width > StripAspectThreshold;
        if (isStrip)
        {
            EnsureBandCapacity(size.Width);
        }

        lock (_sync)
        {
            if (!_window.Contains(pageIndex))
            {
                return isStrip;
            }

            _knownPageSize[pageIndex] = size;
            _stripVerdict[pageIndex] = isStrip;
        }

        try { PageSizeAvailable?.Invoke(pageIndex, size); } catch { }
        return isStrip;
    }

    private void ProcessQueuedPage(int pageIndex)
    {
        lock (_sync)
        {
            _enqueued.Remove(new PipelineRequest(RequestKind.WholePage, pageIndex));
            if (!_window.Contains(pageIndex) || _displayCache.IsCached(DisplayId(pageIndex)))
            {
                return;
            }
        }

        DrainPendingDispose();

        if (LearnsItIsABandableStrip(pageIndex))
        {
            return;
        }

        OnBeforeBackgroundDecode?.Invoke(pageIndex);
        Stats.RecordBackgroundDecode();

        ReaderBitmap decoded;
        try
        {
            decoded = DecodeDisplayTier(pageIndex);
        }
        catch
        {
            return;
        }

        bool landed;
        lock (_sync)
        {
            if (!_window.Contains(pageIndex))
            {
                decoded.Dispose();
                return;
            }
            var stored = _displayCache.LockItem(DisplayId(pageIndex), _ => decoded);
            landed = stored is not null;
            if (stored is not null)
            {
                using (stored)
                {
                    if (!ReferenceEquals(stored.Item, decoded))
                    {
                        decoded.Dispose();
                    }
                }
            }
            else
            {
                decoded.Dispose();
            }

            if (landed && _windowEntryTimestamps.Remove(pageIndex, out long enteredAt))
            {
                Stats.RecordDecodeLatencyMs(Stopwatch.GetElapsedTime(enteredAt).TotalMilliseconds);
            }
        }

        if (landed)
        {
            try { BackgroundDecodeCompleted?.Invoke(pageIndex); } catch { }
        }
    }

    public void Dispose()
    {
        _fringeTimer.Dispose();
        _disposeSweep.Dispose();
        _cts.Cancel();
        try { _consumerLoop.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
        _cts.Dispose();

        lock (_sync)
        {
            _displayCache.Dispose();
            _thumbCache.Dispose();
            _bandCache.Dispose();

            foreach (var entry in _stripSessions.Values)
            {
                lock (entry.Lock) { entry.Session.Dispose(); }
            }
            _stripSessions.Clear();
        }

        var queue = _pendingDispose;
        _ = Task.Delay(TimeSpan.FromSeconds(4)).ContinueWith(_ =>
        {
            lock (queue)
            {
                while (queue.Count > 0)
                {
                    try { queue.Dequeue().Bitmap.Dispose(); } catch { }
                }
            }
        }, TaskScheduler.Default);

        _session?.Dispose();
        _provider.Dispose();
    }
}
