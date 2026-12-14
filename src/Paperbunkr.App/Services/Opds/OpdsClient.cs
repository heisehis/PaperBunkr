using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Opds;

public sealed record OpdsCredentials(string Host, string Username, string Password);

public sealed class OpdsClient
{
    private const int MaxRedirects = 5;

    private readonly Func<HttpClient> _http;

    public OpdsClient(Func<HttpClient>? http = null) =>
        _http = http ?? (() => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(2) });

    public static OpdsCredentials? CredentialsFor(OpdsCatalog catalog, string? password) =>
        string.IsNullOrWhiteSpace(catalog.Username) || password is null || !Uri.TryCreate(catalog.Url, UriKind.Absolute, out var uri)
            ? null
            : new OpdsCredentials(uri.Host, catalog.Username, password);

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, Uri url, OpdsCredentials? credentials, CancellationToken ct, bool headersOnly, long? rangeFrom = null, bool allowUnsatisfiedRange = false)
    {
        for (int hop = 0; ; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (rangeFrom is long from)
            {
                request.Headers.Range = new RangeHeaderValue(from, null);
            }

            if (credentials is not null && string.Equals(url.Host, credentials.Host, StringComparison.OrdinalIgnoreCase))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials.Username + ":" + credentials.Password)));
            }

            var response = await client.SendAsync(request, headersOnly ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                response.Dispose();
                if (hop >= MaxRedirects)
                {
                    throw new HttpRequestException("The catalog redirected too many times.");
                }

                url = location.IsAbsoluteUri ? location : new Uri(url, location);
                continue;
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                response.Dispose();
                throw new UnauthorizedAccessException("The catalog asked for a username and password, or rejected the ones saved.");
            }

            if (allowUnsatisfiedRange && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                return response;
            }

            response.EnsureSuccessStatusCode();
            return response;
        }
    }

    public TimeSpan StallTimeout { get; init; } = TimeSpan.FromSeconds(60);

    public async Task<OpdsFeed> GetFeedAsync(Uri url, OpdsCredentials? credentials, CancellationToken ct = default)
    {
        using var client = _http();
        using var response = await SendAsync(client, url, credentials, ct, headersOnly: false).ConfigureAwait(false);
        string xml = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return OpdsFeedParser.Parse(xml, response.RequestMessage?.RequestUri ?? url);
    }

    public async Task<byte[]> GetBytesAsync(Uri url, OpdsCredentials? credentials, CancellationToken ct = default)
    {
        using var client = _http();
        using var response = await SendAsync(client, url, credentials, ct, headersOnly: false).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    public async Task SendJsonAsync(HttpMethod method, Uri url, string json, OpdsCredentials? credentials, CancellationToken ct = default)
    {
        using var client = _http();
        using var request = new HttpRequestMessage(method, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (credentials is not null && string.Equals(url.Host, credentials.Host, StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials.Username + ":" + credentials.Password)));
        }

        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new UnauthorizedAccessException("The catalog asked for a username and password, or rejected the ones saved.");
        }

        response.EnsureSuccessStatusCode();
    }

    public async Task<Uri?> ResolveSearchAsync(OpdsFeed feed, string query, OpdsCredentials? credentials, CancellationToken ct = default)
    {
        if (feed.Search is null || string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        string template = Uri.UnescapeDataString(feed.Search.OriginalString);
        if (!feed.SearchIsTemplate)
        {
            using var client = _http();
            using var response = await SendAsync(client, feed.Search, credentials, ct, headersOnly: false).ConfigureAwait(false);
            string? found = OpdsFeedParser.ParseOpenSearchTemplate(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            if (found is null)
            {
                return null;
            }

            template = found;
        }

        string filled = template.Replace("{searchTerms}", Uri.EscapeDataString(query.Trim()), StringComparison.Ordinal);
        filled = System.Text.RegularExpressions.Regex.Replace(filled, @"\{[^}]*\?\}", string.Empty);
        return Uri.TryCreate(feed.Search, filled, out var result) ? result : null;
    }

    public static OpdsLink? ChooseAcquisition(IEnumerable<OpdsLink> acquisitions) => ChooseAcquisition(acquisitions, OpdsTarget.Books);

    public static OpdsLink? ChooseAcquisition(IEnumerable<OpdsLink> acquisitions, OpdsTarget target) =>
        acquisitions.Select(l => (Link: l, Rank: FormatRank(l, target))).Where(x => x.Rank < int.MaxValue).OrderBy(x => x.Rank).Select(x => x.Link).FirstOrDefault();

    public static OpdsTarget TargetFor(OpdsEntry entry) =>
        ChooseAcquisition(entry.Acquisitions, OpdsTarget.Comics) is { } link && IsComicArchive(ExtensionFor(link))
            ? OpdsTarget.Comics
            : OpdsTarget.Books;

    public static bool IsComicArchive(string? extension) => extension is ".cbz" or ".cbr" or ".cb7";

    private static int FormatRank(OpdsLink link, OpdsTarget target) => target == OpdsTarget.Comics
        ? ExtensionFor(link) switch
        {
            ".cbz" => 0,
            ".cb7" => 1,
            ".cbr" => 2,
            ".pdf" => 3,
            _ => int.MaxValue,
        }
        : ExtensionFor(link) switch
        {
            ".epub" => 0,
            ".fb2" or ".fb2.zip" => 1,
            ".mobi" or ".azw3" or ".azw" => 2,
            ".pdf" => 3,
            _ => int.MaxValue,
        };

    public static string? ExtensionFor(OpdsLink link)
    {
        string type = (link.Type ?? string.Empty).ToLowerInvariant();
        if (type.Contains("epub")) return ".epub";
        if (type.Contains("pdf")) return ".pdf";
        if (type.Contains("fb2") || type.Contains("fictionbook")) return type.Contains("zip") ? ".fb2.zip" : ".fb2";
        if (type.Contains("mobi")) return ".mobi";
        if (type.Contains("azw")) return ".azw3";
        if (type.Contains("comicbook+zip") || type.Contains("x-cbz")) return ".cbz";
        if (type.Contains("comicbook-rar") || type.Contains("x-cbr")) return ".cbr";
        if (type.Contains("comicbook+7z") || type.Contains("x-cb7")) return ".cb7";

        string path = Uri.TryCreate(link.Href, UriKind.Absolute, out var uri) ? uri.AbsolutePath.ToLowerInvariant() : link.Href.ToLowerInvariant();
        foreach (string ext in new[] { ".epub", ".fb2.zip", ".fb2", ".mobi", ".azw3", ".azw", ".pdf", ".cbz", ".cbr", ".cb7" })
        {
            if (path.EndsWith(ext, StringComparison.Ordinal))
            {
                return ext;
            }
        }

        if (type.Contains("application/zip") || type.Contains("application/x-zip")) return ".cbz";
        if (type.Contains("x-rar")) return ".cbr";
        if (type.Contains("x-7z")) return ".cb7";
        return null;
    }

    public async Task<string> DownloadAsync(OpdsLink link, string folder, string fileNameBase, OpdsCredentials? credentials, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        string extension = ExtensionFor(link) ?? throw new InvalidDataException("That link is not a format Paperbunkr can read.");
        Directory.CreateDirectory(folder);
        string target = UniquePath(folder, SanitizeFileName(fileNameBase), extension);
        string part = target + ".part";
        try
        {
            using var client = _http();
            using var response = await SendAsync(client, new Uri(link.Href), credentials, ct, headersOnly: true).ConfigureAwait(false);
            long? total = response.Content.Headers.ContentLength;
            await using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var dest = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await dest.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    done += read;
                    if (total is > 0)
                    {
                        progress?.Report((double)done / total.Value);
                    }
                }
            }

            File.Move(part, target);
            progress?.Report(1);
            return target;
        }
        catch
        {
            TryDelete(part);
            throw;
        }
    }

    public static string NewPartPath(string folder, string fileNameBase, string extension)
    {
        Directory.CreateDirectory(folder);
        return UniquePath(folder, SanitizeFileName(fileNameBase), extension) + ".part";
    }

    public static string FinalPathFor(string partPath)
    {
        string target = partPath.EndsWith(".part", StringComparison.Ordinal) ? partPath[..^5] : partPath;
        string folder = Path.GetDirectoryName(target) ?? ".";
        string extension = target.EndsWith(".fb2.zip", StringComparison.OrdinalIgnoreCase) ? ".fb2.zip" : Path.GetExtension(target);
        string name = Path.GetFileName(target)[..^extension.Length];
        string path = target;
        for (int n = 2; File.Exists(path); n++)
        {
            path = Path.Combine(folder, $"{name} ({n}){extension}");
        }

        return path;
    }

    public async Task<long> ResumeDownloadAsync(Uri url, string partPath, OpdsCredentials? credentials, IProgress<(long Done, long? Total)>? progress = null, CancellationToken ct = default)
    {
        long existing = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
        using var client = _http();
        var response = await SendAsync(client, url, credentials, ct, headersOnly: true, rangeFrom: existing > 0 ? existing : null, allowUnsatisfiedRange: existing > 0).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && response.Content.Headers.ContentRange?.Length == existing)
        {
            response.Dispose();
            progress?.Report((existing, existing));
            return existing;
        }

        bool rangeUnusable = response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable
            || (response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange?.From is long start && start != existing);
        if (rangeUnusable)
        {
            response.Dispose();
            existing = 0;
            response = await SendAsync(client, url, credentials, ct, headersOnly: true).ConfigureAwait(false);
        }

        using var owned = response;
        bool append = existing > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        long done = append ? existing : 0;
        long? total = response.Content.Headers.ContentLength is long length ? length + done : null;
        progress?.Report((done, total));
        await using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var dest = new FileStream(partPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buffer = new byte[81920];
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
            while (true)
            {
                int read;
                stall.CancelAfter(StallTimeout);
                try
                {
                    read = await source.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    throw new IOException("The catalog stopped sending data.");
                }

                if (read == 0)
                {
                    break;
                }

                await dest.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                done += read;
                progress?.Report((done, total));
            }
        }

        if (total is long expected && done < expected)
        {
            throw new IOException("The download ended before the whole file arrived.");
        }

        return done;
    }

    public static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        if (cleaned.Length > 120)
        {
            cleaned = cleaned[..120].TrimEnd();
        }

        return cleaned.Length == 0 ? "book" : cleaned;
    }

    private static string UniquePath(string folder, string name, string extension)
    {
        string path = Path.Combine(folder, name + extension);
        for (int n = 2; File.Exists(path) || File.Exists(path + ".part"); n++)
        {
            path = Path.Combine(folder, $"{name} ({n}){extension}");
        }

        return path;
    }

    private static void TryDelete(string path)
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
