using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public static class ProviderCoverCandidateCache
{
    private const int MaxEntries = 100;

    private static readonly LruCache<string, Bitmap> _cache = new(MaxEntries);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static async Task<Bitmap?> FetchAsync(string url, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(url, out var cached))
        {
            return cached;
        }

        try
        {
            byte[] bytes = await Http.GetByteArrayAsync(url, cancellationToken).ConfigureAwait(false);
            using var stream = new System.IO.MemoryStream(bytes);
            var bitmap = new Bitmap(stream);
            _cache.Add(url, bitmap);
            return bitmap;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.IO.IOException or NotSupportedException or TaskCanceledException)
        {
            return null;
        }
    }

    public static async Task<byte[]?> DownloadBytesAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            return await Http.GetByteArrayAsync(url, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }
}
