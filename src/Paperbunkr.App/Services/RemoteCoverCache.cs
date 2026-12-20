using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public static class RemoteCoverCache
{
    public const int DecodeWidth = 240;
    private const int MaxMemoryEntries = 300;
    private const int MaxConcurrentDownloads = 4;

    private static readonly LruCache<string, Bitmap> Memory = new(MaxMemoryEntries);
    private static readonly SemaphoreSlim DownloadSlots = new(MaxConcurrentDownloads);

    public static string CacheDirectory { get; set; } = Paperbunkr.Data.AppDataPaths.Combine("remote-covers");

    public static HttpClient Http { get; set; } = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static bool IsFetchable(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    public static Bitmap? TryGetCached(string url) => Memory.TryGetValue(url, out var bitmap) ? bitmap : null;

    public static async Task<Bitmap?> GetAsync(string url, CancellationToken cancellationToken)
    {
        if (!IsFetchable(url))
        {
            return null;
        }

        if (Memory.TryGetValue(url, out var cached))
        {
            return cached;
        }

        try
        {
            string path = PathFor(url);
            byte[]? bytes = File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false) : null;

            if (bytes is null)
            {
                await DownloadSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    bytes = await Http.GetByteArrayAsync(url, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    DownloadSlots.Release();
                }

                Directory.CreateDirectory(CacheDirectory);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                await File.WriteAllBytesAsync(temp, bytes, cancellationToken).ConfigureAwait(false);
                File.Move(temp, path, overwrite: true);
            }

            using var stream = new MemoryStream(bytes, writable: false);
            Bitmap bitmap;
            try
            {
                bitmap = Bitmap.DecodeToWidth(stream, DecodeWidth, BitmapInterpolationMode.HighQuality);
            }
            catch (NullReferenceException)
            {
                File.Delete(path);
                return null;
            }

            Memory.Add(url, bitmap);
            return bitmap;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or NotSupportedException or TaskCanceledException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static string PathFor(string url) =>
        Path.Combine(CacheDirectory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..32] + ".img");
}
