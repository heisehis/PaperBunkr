using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;

namespace Paperbunkr.Benchmarks;

public static class SyntheticArchive
{
    public enum Profile
    {
        Manga,
        Comic,
        WebtoonStrip
    }

    public static (int Width, int Height) Dimensions(Profile p) => p switch
    {
        Profile.Manga => (1600, 2560),
        Profile.Comic => (2048, 3072),
        Profile.WebtoonStrip => (800, 12000),
        _ => (1600, 2560)
    };

    public static string CreateCbz(string dir, Profile profile, int pageCount)
    {
        Directory.CreateDirectory(dir);
        var (w, h) = Dimensions(profile);
        string path = Path.Combine(dir, $"synthetic_{profile}_{pageCount}p_{w}x{h}.cbz");
        if (File.Exists(path))
        {
            return path;
        }

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var rng = new Random(1234);
        var encoder = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
        using var jpegParams = new EncoderParameters(1);
        jpegParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 82L);

        for (int i = 0; i < pageCount; i++)
        {
            using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(rng.Next(256), rng.Next(256), rng.Next(256)));
                for (int band = 0; band < 24; band++)
                {
                    int y = band * h / 24;
                    using var brush = new SolidBrush(Color.FromArgb(rng.Next(256), rng.Next(256), rng.Next(256)));
                    g.FillRectangle(brush, 0, y, w, h / 48);
                }
            }

            var entry = zip.CreateEntry($"page_{i:D4}.jpg", CompressionLevel.NoCompression);
            using var entryStream = entry.Open();
            bmp.Save(entryStream, encoder, jpegParams);
        }

        return path;
    }
}
