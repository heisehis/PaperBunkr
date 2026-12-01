using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Covers;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class CoverImageCacheTests : IDisposable
{
    private readonly string _originalThumbnailDirectory;
    private readonly string _originalCustomDirectory;
    private readonly string _thumbnailDirectory;
    private readonly string _customDirectory;
    private readonly string _cbzPath;

    public CoverImageCacheTests()
    {
        _originalThumbnailDirectory = CoverThumbnailPaths.ThumbnailDirectory;
        _originalCustomDirectory = CustomCoverPaths.Directory;
        string root = Path.Combine(Path.GetTempPath(), $"paperbunkr_cache_test_{Guid.NewGuid():N}");
        _thumbnailDirectory = Path.Combine(root, "thumbnails");
        _customDirectory = Path.Combine(root, "custom-covers");
        CoverThumbnailPaths.ThumbnailDirectory = _thumbnailDirectory;
        CustomCoverPaths.Directory = _customDirectory;

        _cbzPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_cache_cbz_{Guid.NewGuid():N}.cbz");
    }

    public void Dispose()
    {
        string root = Path.GetDirectoryName(_thumbnailDirectory)!;
        CoverThumbnailPaths.ThumbnailDirectory = _originalThumbnailDirectory;
        CustomCoverPaths.Directory = _originalCustomDirectory;

        try
        {
            if (File.Exists(_cbzPath)) File.Delete(_cbzPath);
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static CoverThumbnailService Service() => new();

    [Fact]
    public void Get_ReturnsSameInstance_OnRepeatedLookups()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 101, _cbzPath, fileSize: 5);
        string stem = CoverFingerprint.Stem(101, _cbzPath, 5);

        var first = CoverImageCache.Get(stem);
        var second = CoverImageCache.Get(stem);

        Assert.NotNull(first);
        Assert.Same(first, second);
    }

    [Fact]
    public void Get_ReturnsNull_ForMissingThumbnail()
    {
        Assert.Null(CoverImageCache.Get("999999-deadbeef"));
    }

    [Fact]
    public void TryGetCached_Misses_WithoutDecodingFromDisk()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 401, _cbzPath, fileSize: 1);
        string stem = CoverFingerprint.Stem(401, _cbzPath, 1);
        Assert.False(CoverImageCache.TryGetCached(stem, out var bitmap));
        Assert.Null(bitmap);
    }

    [Fact]
    public void DecodeFromDisk_ReturnsBitmap_WithoutPopulatingTheCache()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 402, _cbzPath, fileSize: 1);
        string stem = CoverFingerprint.Stem(402, _cbzPath, 1);

        var decoded = CoverImageCache.DecodeFromDisk(stem);

        Assert.NotNull(decoded);
        Assert.False(CoverImageCache.TryGetCached(stem, out _));
    }

    [Fact]
    public void DecodeFromDisk_ReturnsNull_ForMissingFile()
    {
        Assert.Null(CoverImageCache.DecodeFromDisk("777777-deadbeef"));
    }

    [Fact]
    public void StoreIfAbsent_KeepsTheFirstInstance_WhenTwoDecodesRace()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 403, _cbzPath, fileSize: 1);
        string stem = CoverFingerprint.Stem(403, _cbzPath, 1);

        var first = CoverImageCache.DecodeFromDisk(stem)!;
        var second = CoverImageCache.DecodeFromDisk(stem)!;

        var winner = CoverImageCache.StoreIfAbsent(stem, first);
        var loser = CoverImageCache.StoreIfAbsent(stem, second);

        Assert.Same(first, winner);
        Assert.Same(first, loser);
        Assert.Same(first, CoverImageCache.Get(stem));
    }

    [Fact]
    public void Get_ServesTheSameCover_RegardlessOfThePathTheKeyWasComputedFrom()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 101, _cbzPath, fileSize: 100);

        var viaOnePath = CoverImageCache.Get(CoverFingerprint.Stem(101, _cbzPath, 100));
        var viaAnother = CoverImageCache.Get(CoverFingerprint.Stem(101, "C:/somewhere/else.cbz", 200));

        Assert.NotNull(viaOnePath);
        Assert.Same(viaOnePath, viaAnother);
    }

    [Fact]
    public void Get_PrefersACustomCover_OverAGeneratedOne()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 550, _cbzPath, fileSize: 1);
        Directory.CreateDirectory(_customDirectory);
        File.Copy(CoverThumbnailPaths.GetCachePath(550), CustomCoverPaths.GetCachePath(550));

        var served = CoverImageCache.DecodeFromDisk("550");
        Assert.NotNull(served);
        Assert.True(File.Exists(CustomCoverPaths.GetCachePath(550)));
    }

    [Fact]
    public void Clear_EmptiesTheInMemoryCache()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 560, _cbzPath, fileSize: 1);
        Assert.NotNull(CoverImageCache.Get("560"));
        Assert.True(CoverImageCache.TryGetCached("560", out _));

        CoverImageCache.Clear();

        Assert.False(CoverImageCache.TryGetCached("560", out _));
    }

    [Fact]
    public void Invalidate_DeletesEveryOnDiskFileForThatId()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 202, _cbzPath, fileSize: 1);
        File.WriteAllBytes(CoverThumbnailPaths.GetCachePath("202-0badc0de"), new byte[] { 1 });
        Assert.Equal(2, CoverThumbnailPaths.EnumerateForIssue(202).Count());

        CoverImageCache.Invalidate(202);

        Assert.Empty(CoverThumbnailPaths.EnumerateForIssue(202));
    }

    [Fact]
    public void Invalidate_ClearsTheInMemoryEntry_SoGetStopsServingItAfterTheFileIsGone()
    {
        CbzFixture.Create(_cbzPath, pageCount: 1);
        Service().TryGenerateThumbnail(issueId: 303, _cbzPath, fileSize: 7);
        string stem = CoverFingerprint.Stem(303, _cbzPath, 7);
        Assert.NotNull(CoverImageCache.Get(stem));

        CoverImageCache.Invalidate(303);

        Assert.Null(CoverImageCache.Get(stem));
    }

    [Fact]
    public void Invalidate_NeverCached_DoesNotThrow()
    {
        Assert.Null(Record.Exception(() => CoverImageCache.Invalidate(issueId: 888888)));
    }
}
