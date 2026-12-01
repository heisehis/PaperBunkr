using Avalonia;
using Avalonia.Headless;
using Avalonia.Skia;
using BenchmarkDotNet.Attributes;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.Benchmarks;

[MemoryDiagnoser]
public class WebtoonScrollBenchmarks
{
    private string _webtoonCbz = "";

    [GlobalSetup]
    public void Setup()
    {
        AppBuilder.Configure<Application>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();

        var dir = Path.Combine(Path.GetTempPath(), "paperbunkr_bench");
        _webtoonCbz = SyntheticArchive.CreateCbz(dir, SyntheticArchive.Profile.WebtoonStrip, pageCount: 1);
    }

    private static void SettleClassification(ReaderImagePipeline pipeline)
    {
        var landed = new ManualResetEventSlim(false);
        pipeline.PageSizeAvailable += (i, _) => { if (i == 0) landed.Set(); };
        pipeline.SetVirtualizationWindow(0, 0);
        landed.Wait(TimeSpan.FromSeconds(5));
        Thread.Sleep(50);
    }

    [Benchmark(Description = "Whole-strip decode (800x12000, unbanded baseline)", Baseline = true)]
    public int WholeStripDecode()
    {
        using var pipeline = ReaderImagePipeline.TryOpen(_webtoonCbz)!;
        pipeline.SetViewportWidth(800);
        return pipeline.GetPage(0).PixelSize.Height;
    }

    [Benchmark(Description = "Banded scroll, forward-sequential through whole strip")]
    public long ForwardSequentialScroll()
    {
        using var pipeline = ReaderImagePipeline.TryOpen(_webtoonCbz)!;
        pipeline.SetViewportWidth(800);
        SettleClassification(pipeline);

        int bandCount = (int)Math.Ceiling(12000.0 / ReaderImagePipeline.BandHeight);
        long bytes = 0;
        for (int b = 0; b < bandCount; b++)
        {
            var landed = new ManualResetEventSlim(false);
            pipeline.BackgroundDecodeCompleted += p => { if (p == 0) landed.Set(); };
            pipeline.SetStripBandWindow(0, b, b);
            landed.Wait(TimeSpan.FromSeconds(5));
            bytes += pipeline.DecodedBandBytes;
        }
        return bytes;
    }

    [Benchmark(Description = "Banded scroll, reverse-jump session restart (last band, then band 0)")]
    public long ReverseJumpRestart()
    {
        using var pipeline = ReaderImagePipeline.TryOpen(_webtoonCbz)!;
        pipeline.SetViewportWidth(800);
        SettleClassification(pipeline);

        int lastBand = (int)Math.Ceiling(12000.0 / ReaderImagePipeline.BandHeight) - 1;

        var firstLanded = new ManualResetEventSlim(false);
        pipeline.BackgroundDecodeCompleted += p => { if (p == 0) firstLanded.Set(); };
        pipeline.SetStripBandWindow(0, lastBand, lastBand);
        firstLanded.Wait(TimeSpan.FromSeconds(5));
        long bytes = pipeline.DecodedBandBytes;

        var secondLanded = new ManualResetEventSlim(false);
        pipeline.BackgroundDecodeCompleted += p => { if (p == 0) secondLanded.Set(); };
        pipeline.SetStripBandWindow(0, 0, 0);
        secondLanded.Wait(TimeSpan.FromSeconds(5));
        bytes += pipeline.DecodedBandBytes;

        return bytes;
    }
}
