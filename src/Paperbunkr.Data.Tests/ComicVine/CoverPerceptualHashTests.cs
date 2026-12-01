using Paperbunkr.Data.ComicVine.Scraping;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Paperbunkr.Data.Tests.ComicVine;

public sealed class CoverPerceptualHashTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    public void Dispose()
    {
        foreach (var path in _tempFiles)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
        }
    }

    private string WriteTempImage(byte[] bytes)
    {
        string path = Path.Combine(Path.GetTempPath(), $"paperbunkr_coverhash_test_{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, bytes);
        _tempFiles.Add(path);
        return path;
    }

    private static byte[] TopLightBottomDark(int size = 64)
    {
        using var image = new Image<Rgba32>(size, size);
        var light = new Rgba32(240, 240, 240);
        var dark = new Rgba32(15, 15, 15);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                image[x, y] = y < size / 2 ? light : dark;
            }
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static byte[] TopLightBottomDarkWithCorner(int size = 64)
    {
        using var image = new Image<Rgba32>(size, size);
        var light = new Rgba32(240, 240, 240);
        var dark = new Rgba32(15, 15, 15);
        var corner = new Rgba32(200, 200, 200);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                image[x, y] = x < 4 && y < 4 ? corner : (y < size / 2 ? light : dark);
            }
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static byte[] BottomLightTopDark(int size = 64)
    {
        using var image = new Image<Rgba32>(size, size);
        var light = new Rgba32(240, 240, 240);
        var dark = new Rgba32(15, 15, 15);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                image[x, y] = y < size / 2 ? dark : light;
            }
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    [Fact]
    public void HashFromBytes_NearIdenticalImages_ScoreHighSimilarity()
    {
        ulong? hash1 = CoverPerceptualHash.HashFromBytes(TopLightBottomDark());
        ulong? hash2 = CoverPerceptualHash.HashFromBytes(TopLightBottomDarkWithCorner());

        Assert.NotNull(hash1);
        Assert.NotNull(hash2);
        Assert.True(CoverPerceptualHash.Similarity(hash1.Value, hash2.Value) > 0.87);
    }

    [Fact]
    public void HashFromBytes_VeryDifferentImages_ScoreLowSimilarity()
    {
        ulong? topLight = CoverPerceptualHash.HashFromBytes(TopLightBottomDark());
        ulong? bottomLight = CoverPerceptualHash.HashFromBytes(BottomLightTopDark());

        Assert.NotNull(topLight);
        Assert.NotNull(bottomLight);
        Assert.True(CoverPerceptualHash.Similarity(topLight.Value, bottomLight.Value) < 0.3);
    }

    [Fact]
    public void HashFromBytes_IdenticalImages_AreExactlyOne()
    {
        byte[] bytes = TopLightBottomDark();
        ulong? hash1 = CoverPerceptualHash.HashFromBytes(bytes);
        ulong? hash2 = CoverPerceptualHash.HashFromBytes(bytes);

        Assert.Equal(1.0, CoverPerceptualHash.Similarity(hash1!.Value, hash2!.Value));
    }

    [Fact]
    public void HashFromBytes_GarbageBytes_ReturnsNull()
    {
        Assert.Null(CoverPerceptualHash.HashFromBytes(new byte[] { 1, 2, 3, 4 }));
        Assert.Null(CoverPerceptualHash.HashFromBytes(null));
        Assert.Null(CoverPerceptualHash.HashFromBytes(Array.Empty<byte>()));
    }

    [Fact]
    public void HashFromFile_MissingFile_ReturnsNull()
    {
        Assert.Null(CoverPerceptualHash.HashFromFile(null));
        Assert.Null(CoverPerceptualHash.HashFromFile(""));
        Assert.Null(CoverPerceptualHash.HashFromFile(@"C:\this\does\not\exist.png"));
    }

    [Fact]
    public void HashFromFile_RealImage_MatchesHashFromBytes()
    {
        byte[] bytes = TopLightBottomDark();
        string path = WriteTempImage(bytes);

        ulong? fromFile = CoverPerceptualHash.HashFromFile(path);
        ulong? fromBytes = CoverPerceptualHash.HashFromBytes(bytes);

        Assert.Equal(fromBytes, fromFile);
    }
}
