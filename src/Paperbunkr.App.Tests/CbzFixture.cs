using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;

namespace Paperbunkr.App.Tests;

internal static class CbzFixture
{
    public static string Create(string path, int pageCount, cYo.Projects.ComicRack.Engine.ComicInfo? comicInfo = null, Func<int, Size>? pageSize = null, Func<int, ImageFormat>? imageFormat = null)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var colors = new[] { Color.Firebrick, Color.SteelBlue, Color.Goldenrod, Color.SeaGreen, Color.Orchid };

        for (int i = 0; i < pageCount; i++)
        {
            var format = imageFormat?.Invoke(i) ?? ImageFormat.Png;
            string extension = ReferenceEquals(format, ImageFormat.Jpeg) ? "jpg" : "png";
            var entry = zip.CreateEntry($"page_{i:D3}.{extension}", CompressionLevel.Fastest);
            var size = pageSize?.Invoke(i) ?? new Size(64, 96);
            using var bitmap = new Bitmap(size.Width, size.Height);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(colors[i % colors.Length]);
            }

            using var entryStream = entry.Open();
            bitmap.Save(entryStream, format);
        }

        if (comicInfo is not null)
        {
            byte[] xml = comicInfo.ToArray();
            var infoEntry = zip.CreateEntry("ComicInfo.xml", CompressionLevel.Fastest);
            using var infoStream = infoEntry.Open();
            infoStream.Write(xml, 0, xml.Length);
        }

        return path;
    }
}
