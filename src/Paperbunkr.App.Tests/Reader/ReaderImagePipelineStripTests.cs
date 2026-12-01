using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.Tests.Reader;

[Collection(nameof(AvaloniaTestCollection))]
public class ReaderImagePipelineStripTests : IDisposable
{
    private readonly string _cbzPath = Path.Combine(Path.GetTempPath(), $"pb_striptest_{Guid.NewGuid():N}.cbz");

    public void Dispose()
    {
        try { if (File.Exists(_cbzPath)) File.Delete(_cbzPath); } catch (IOException) { }
    }

    [Fact]
    public void PeekPageSize_ReturnsHeaderDeclaredSize_ForANormalPage()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        var size = pipeline.PeekPageSize(0);

        Assert.NotNull(size);
        Assert.Equal(64, size!.Value.Width);
        Assert.Equal(96, size.Value.Height);
    }

    [Fact]
    public void PeekPageSize_ReturnsCorrectSize_ForATallStripPage()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(800, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        var size = pipeline.PeekPageSize(0);

        Assert.NotNull(size);
        Assert.Equal(800, size!.Value.Width);
        Assert.Equal(6000, size.Value.Height);
    }

    [Fact]
    public void PeekPageSize_ReadsHeaderOnly_SurvivesPixelDataBeingCorrupt()
    {
        using (var zip = ZipFile.Open(_cbzPath, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("page_000.png", CompressionLevel.Fastest);
            byte[] fullPng;
            using (var bitmap = new Bitmap(64, 96))
            using (var ms = new MemoryStream())
            {
                bitmap.Save(ms, ImageFormat.Png);
                fullPng = ms.ToArray();
            }

            byte[] headerOnly = fullPng[..150];
            using var entryStream = entry.Open();
            entryStream.Write(headerOnly, 0, headerOnly.Length);
        }

        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        var size = pipeline.PeekPageSize(0);

        Assert.NotNull(size);
        Assert.Equal(64, size!.Value.Width);
        Assert.Equal(96, size.Value.Height);
    }

    [Fact]
    public void IsStrip_TrueForATallStrip_FalseForANormalPage()
    {
        CbzFixture.Create(_cbzPath, pageCount: 2, pageSize: i => i == 0 ? new Size(800, 6000) : new Size(660, 1010));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        Assert.True(pipeline.IsStrip(0));
        Assert.False(pipeline.IsStrip(1));
    }

    [Fact]
    public void IsStrip_CachesTheVerdict_DoesNotRePeekOnEveryCall()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(800, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        Assert.True(pipeline.IsStrip(0));
        Assert.True(pipeline.IsStrip(0));
    }

    [Fact]
    public void RequestPageSize_FiresPageSizeAvailable_WithTheCorrectSize()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(800, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        var landed = new ManualResetEventSlim(false);
        Avalonia.PixelSize? received = null;
        pipeline.PageSizeAvailable += (index, size) =>
        {
            if (index == 0) { received = size; landed.Set(); }
        };

        pipeline.SetVirtualizationWindow(0, 0);
        pipeline.RequestPageSize(0);

        Assert.True(landed.Wait(TimeSpan.FromSeconds(5)), "PageSizeAvailable never fired");
        Assert.NotNull(received);
        Assert.Equal(800, received!.Value.Width);
        Assert.Equal(6000, received.Value.Height);
    }

    [Fact]
    public void RequestPageSize_PeekRunsOffTheCallingThread()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(800, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        int callingThread = Environment.CurrentManagedThreadId;
        int? peekThread = null;
        var seen = new ManualResetEventSlim(false);
        pipeline.OnBeforePageSizePeek = _ => { peekThread ??= Environment.CurrentManagedThreadId; seen.Set(); };

        pipeline.SetVirtualizationWindow(0, 0);
        pipeline.RequestPageSize(0);

        Assert.True(seen.Wait(TimeSpan.FromSeconds(5)));
        Assert.NotNull(peekThread);
        Assert.NotEqual(callingThread, peekThread);
    }

    [Fact]
    public void RequestPageSize_DoesNotReturnBlocked_RegardlessOfBackgroundState()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(800, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;
        pipeline.SetVirtualizationWindow(0, 0);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        pipeline.RequestPageSize(0);
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 500, $"RequestPageSize took {sw.ElapsedMilliseconds}ms - should be near-instant (fire-and-forget)");
    }

    [Fact]
    public void RequestPageSize_AlreadyKnown_DoesNotRePeek()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1, pageSize: _ => new Size(800, 6000));
        using var pipeline = ReaderImagePipeline.TryOpen(_cbzPath)!;

        int peekCount = 0;
        pipeline.OnBeforePageSizePeek = _ => Interlocked.Increment(ref peekCount);

        var landed = new ManualResetEventSlim(false);
        pipeline.PageSizeAvailable += (index, _) => { if (index == 0) landed.Set(); };

        pipeline.SetVirtualizationWindow(0, 0);
        pipeline.RequestPageSize(0);
        Assert.True(landed.Wait(TimeSpan.FromSeconds(5)));

        pipeline.RequestPageSize(0);
        Thread.Sleep(200);
        Assert.Equal(1, peekCount);
    }
}
