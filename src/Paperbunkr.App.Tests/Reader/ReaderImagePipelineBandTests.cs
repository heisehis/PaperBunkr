using System.Drawing;
using System.Drawing.Imaging;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.Tests.Reader;

[Collection(nameof(AvaloniaTestCollection))]
public class ReaderImagePipelineBandTests : IDisposable
{
    private readonly string _cbzPath = Path.Combine(Path.GetTempPath(), $"pb_bandtest_{Guid.NewGuid():N}.cbz");

    public void Dispose()
    {
        try { if (File.Exists(_cbzPath)) File.Delete(_cbzPath); } catch (IOException) { }
    }

    private static void OpenAndSettleFirstPass(ReaderImagePipeline pipeline, int pageIndex)
    {
        var sizeLanded = new ManualResetEventSlim(false);
        pipeline.PageSizeAvailable += (index, _) => { if (index == pageIndex) sizeLanded.Set(); };

        var decodeLanded = new ManualResetEventSlim(false);
        pipeline.BackgroundDecodeCompleted += p => { if (p == pageIndex) decodeLanded.Set(); };

        pipeline.SetVirtualizationWindow(pageIndex, pageIndex);

        Assert.True(sizeLanded.Wait(TimeSpan.FromSeconds(10)), "page size never landed");
        if (!pipeline.IsKnownBandableStrip(pageIndex))
        {
            Assert.True(decodeLanded.Wait(TimeSpan.FromSeconds(10)), "priming whole-page decode never landed");
        }

        Thread.Sleep(50);
    }

    [Fact]
    public void AJpegStrip_IsRecognisedFromItsHeader_AndNeverDecodedWhole()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(200, 10000), imageFormat: _ => ImageFormat.Jpeg);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);
        Thread.Sleep(200);

        Assert.True(pipeline.IsKnownBandableStrip(0));
        Assert.Null(pipeline.TryGetCachedPage(0));
        Assert.Equal(0, pipeline.DecodedPageCount);
    }

    [Fact]
    public void AnOrdinaryJpegPage_IsStillDecodedWhole()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(400, 600), imageFormat: _ => ImageFormat.Jpeg);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);

        Assert.False(pipeline.IsKnownBandableStrip(0));
        Assert.NotNull(pipeline.TryGetCachedPage(0));
    }

    [Fact]
    public void SetStripBandWindow_DecodesRequestedBands_ForAJpegStrip()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(200, 10000), imageFormat: _ => ImageFormat.Jpeg);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);
        Assert.True(pipeline.IsStrip(0));

        var landed = new ManualResetEventSlim(false);
        pipeline.BackgroundDecodeCompleted += p => { if (p == 0) landed.Set(); };
        pipeline.SetStripBandWindow(0, minBand: 0, maxBand: 0);

        Assert.True(landed.Wait(TimeSpan.FromSeconds(5)), "band 0 never decoded");
        var band0 = pipeline.TryGetCachedBand(0, 0);
        Assert.NotNull(band0);
        Assert.Equal(200, band0!.PixelSize.Width);
        Assert.Equal(ReaderImagePipeline.BandHeight, band0.PixelSize.Height);
    }

    [Fact]
    public void SetStripBandWindow_SequentialBands_EachCorrectlyClippedOrFull()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(200, 10000), imageFormat: _ => ImageFormat.Jpeg);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);

        var allLanded = new ManualResetEventSlim(false);
        var landedBands = new HashSet<int>();
        pipeline.BackgroundDecodeCompleted += _ =>
        {
            for (int b = 0; b <= 2; b++)
            {
                if (pipeline.TryGetCachedBand(0, b) is not null) lock (landedBands) landedBands.Add(b);
            }
            lock (landedBands) { if (landedBands.Count == 3) allLanded.Set(); }
        };

        pipeline.SetStripBandWindow(0, minBand: 0, maxBand: 2);

        Assert.True(allLanded.Wait(TimeSpan.FromSeconds(5)), "not all 3 bands landed");
        Assert.Equal(ReaderImagePipeline.BandHeight, pipeline.TryGetCachedBand(0, 0)!.PixelSize.Height);
        Assert.Equal(ReaderImagePipeline.BandHeight, pipeline.TryGetCachedBand(0, 1)!.PixelSize.Height);
        Assert.Equal(10000 - (2 * ReaderImagePipeline.BandHeight), pipeline.TryGetCachedBand(0, 2)!.PixelSize.Height);
    }

    [Fact]
    public void SetStripBandWindow_PngStrip_FallsBackToWholePageDecode()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(200, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);
        Assert.True(pipeline.IsStrip(0));

        pipeline.SetStripBandWindow(0, minBand: 0, maxBand: 0);
        Thread.Sleep(300);

        Assert.Null(pipeline.TryGetCachedBand(0, 0));
        Assert.NotNull(pipeline.TryGetCachedPage(0));
    }

    [Fact]
    public void SetStripBandWindow_StaleRequest_SkippedOnceWindowMovesOn()
    {
        const int pageCount = 6;
        const int lastIndex = pageCount - 1;
        CbzFixture.Create(_cbzPath, pageCount, pageSize: i => i == 0 ? new Size(200, 40000) : new Size(64, 96),
            imageFormat: i => i == 0 ? ImageFormat.Jpeg : ImageFormat.Png);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);

        var gate = new ManualResetEventSlim(false);
        var enteredGate = new ManualResetEventSlim(false);
        var order = new System.Collections.Generic.List<string>();
        pipeline.OnBeforeBackgroundDecode = p =>
        {
            lock (order) order.Add($"OnBeforeBackgroundDecode({p}) @ {DateTime.UtcNow:HH:mm:ss.fff}");
            if (p == 0) { enteredGate.Set(); gate.Wait(TimeSpan.FromSeconds(5)); }
        };
        pipeline.BackgroundDecodeCompleted += p => { lock (order) order.Add($"BackgroundDecodeCompleted({p}) @ {DateTime.UtcNow:HH:mm:ss.fff}"); };

        pipeline.SetStripBandWindow(0, minBand: 9, maxBand: 9);
        Assert.True(enteredGate.Wait(TimeSpan.FromSeconds(5)), "band request never reached the consumer loop");

        pipeline.SetVirtualizationWindow(lastIndex, lastIndex);
        lock (order) order.Add($"SetVirtualizationWindow({lastIndex}) issued @ {DateTime.UtcNow:HH:mm:ss.fff}");
        gate.Set();

        Thread.Sleep(300);
        var band9 = pipeline.TryGetCachedBand(0, 9);
        string trace = string.Join("\n", order);
        Assert.True(band9 is null, $"band 9 decoded when it should have been stale. Trace:\n{trace}");
    }

    [Fact]
    public void SetStripBandWindow_ScrollingThroughAWholeStrip_KeepsResidentBandBytesBounded()
    {
        const int width = 800;
        const int height = 45000;
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(width, height), imageFormat: _ => ImageFormat.Jpeg);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        OpenAndSettleFirstPass(pipeline, 0);
        Assert.True(pipeline.IsStrip(0));

        int kept = 1 + (2 * (StripBandPlan.Margin + StripBandPlan.MaxPrefetch + StripBandPlan.KeepSlack));
        long bound = ((long)kept * ReaderImagePipeline.BandHeight * width * 4) + (8L * 1024 * 1024);
        int bandCount = (int)Math.Ceiling(height / (double)ReaderImagePipeline.BandHeight);
        Assert.True(kept < bandCount, "the strip must be taller than what the plan keeps, or the bound proves nothing");

        for (int center = 0; center < bandCount; center++)
        {
            var landed = new ManualResetEventSlim(false);
            pipeline.BackgroundDecodeCompleted += p => { if (p == 0) landed.Set(); };

            pipeline.SetStripBandWindow(0, minBand: center, maxBand: center);
            landed.Wait(TimeSpan.FromSeconds(5));
            Thread.Sleep(50);

            Assert.True(pipeline.DecodedBandBytes <= bound,
                $"resident band bytes {pipeline.DecodedBandBytes:N0} exceeded bound {bound:N0} at scroll step (center band {center})");
        }
    }
}
