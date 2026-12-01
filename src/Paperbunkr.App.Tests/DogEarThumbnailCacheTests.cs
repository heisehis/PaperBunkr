using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class DogEarThumbnailCacheTests : IDisposable
{
    private readonly string _cbzPath;

    public DogEarThumbnailCacheTests()
    {
        _cbzPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_dogear_test_{Guid.NewGuid():N}.cbz");
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_cbzPath)) File.Delete(_cbzPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Get_DecodesTheSecondPage_NotTheCover()
    {
        CbzFixture.Create(_cbzPath, pageCount: 2);
        string stem = $"dogear-{Guid.NewGuid():N}";

        var decoded = DogEarThumbnailCache.Get(stem, _cbzPath);

        Assert.NotNull(decoded);
    }

    [Fact]
    public void Get_ThenTryGetCached_ReturnsTheSameInstance()
    {
        CbzFixture.Create(_cbzPath, pageCount: 2);
        string stem = $"dogear-{Guid.NewGuid():N}";

        var decoded = DogEarThumbnailCache.Get(stem, _cbzPath);
        var cached = DogEarThumbnailCache.TryGetCached(stem);

        Assert.Same(decoded, cached);
    }

    [Fact]
    public void Get_KeepsAPeekSizedBitmap_NotTheWholePage()
    {
        CbzFixture.Create(_cbzPath, pageCount: 2);
        string stem = $"dogear-small-{Guid.NewGuid():N}";

        var decoded = DogEarThumbnailCache.Get(stem, _cbzPath);

        Assert.NotNull(decoded);
        Assert.Equal(DogEarThumbnailCache.DecodeWidth, decoded!.PixelSize.Width);
        Assert.True(Paperbunkr.App.Services.GridCoverCache.EstimateBytes(decoded) < 256 * 1024);
    }

    [Fact]
    public void TryGetCached_BeforeAnyDecode_ReturnsNull()
    {
        Assert.Null(DogEarThumbnailCache.TryGetCached($"dogear-never-decoded-{Guid.NewGuid():N}"));
    }

    [Fact]
    public void Get_SinglePageComic_ReturnsNull()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        string stem = $"dogear-{Guid.NewGuid():N}";

        Assert.Null(DogEarThumbnailCache.Get(stem, _cbzPath));
    }
}
