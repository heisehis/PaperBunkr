using System.Globalization;
using System.Text.Json.Nodes;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine;

public sealed class VerseDbComicProvider(VerseDbClient client) : IComicProvider
{
    private const int SeriesPageSize = 50;
    private const int IssuePageSize = 100;
    private const int MaxIssuePages = 10;

    public ComicProvider Kind => ComicProvider.VerseDB;

    public Task<IReadOnlyList<ComicVineVolume>> SearchVolumesAsync(string query, CancellationToken cancellationToken) =>
        SearchVolumesAsync(query, SeriesPageSize, cancellationToken);

    public async Task<IReadOnlyList<ComicVineVolume>> SearchVolumesAsync(string query, int maxResults, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<ComicVineVolume>();

        var volumes = new List<ComicVineVolume>();
        int pages = Math.Clamp((maxResults + SeriesPageSize - 1) / SeriesPageSize, 1, 3);
        for (int page = 1; page <= pages; page++)
        {
            JsonObject? response = await Guard(() => client.SearchSeriesAsync(query.Trim(), page, SeriesPageSize, cancellationToken)).ConfigureAwait(false);
            var items = Items(response);
            volumes.AddRange(items.Select(MapVolume).Where(v => v is not null).Cast<ComicVineVolume>());
            if (items.Count < SeriesPageSize) break;
        }

        return volumes;
    }

    public async Task<ComicVineVolume?> GetVolumeAsync(int volumeId, CancellationToken cancellationToken)
    {
        if (volumeId <= 0) return null;
        JsonObject? response = await Guard(() => client.GetSeriesAsync(volumeId.ToString(CultureInfo.InvariantCulture), cancellationToken)).ConfigureAwait(false);
        return response?["data"] is JsonObject data ? MapVolume(data) : null;
    }

    public async Task<IReadOnlyList<ComicVineIssue>> GetVolumeIssuesAsync(int volumeId, CancellationToken cancellationToken)
    {
        var issues = new List<ComicVineIssue>();
        if (volumeId <= 0) return issues;

        for (int page = 1; page <= MaxIssuePages; page++)
        {
            JsonObject? response = await Guard(() => client.SearchSeriesIssuesAsync(volumeId, page: page, limit: IssuePageSize, cancellationToken: cancellationToken)).ConfigureAwait(false);
            var items = Items(response);
            foreach (var item in items)
            {
                int id = Integer(item["id"]);
                string? number = Text(item["issue_number"]);
                if (id <= 0 || number is null) continue;
                issues.Add(new ComicVineIssue(id, number, Text(item["name"]), Date(item["release_date"]), Date(item["cover_date"]),
                    Text(item["images"]?["cover_md"]) ?? Text(item["cover_url"]), volumeId));
            }

            if (items.Count < IssuePageSize) break;
        }

        return issues;
    }

    public Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken) =>
        new VerseDbScrapeAdapter(client).GetIssueDetailsAsync(issueId, cancellationToken);

    private static async Task<JsonObject?> Guard(Func<Task<JsonObject?>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (VerseDbApiException ex)
        {
            throw new ComicVineException(ex.Message, ex.StatusCode is { } status ? (int)status : null) { HttpStatus = ex.StatusCode is { } http ? (int)http : null };
        }
    }

    private static IReadOnlyList<JsonObject> Items(JsonObject? response) =>
        (response?["data"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new List<JsonObject>();

    private static ComicVineVolume? MapVolume(JsonObject item)
    {
        int id = Integer(item["id"]);
        string? name = Text(item["display_name"]) ?? Text(item["name"]) ?? Text(item["original_name"]);
        if (id <= 0 || name is null) return null;

        return new ComicVineVolume(
            id,
            name,
            Text(item["publisher_name"]) ?? Text(item["publisher"]?["name"]),
            int.TryParse(Text(item["start_year"]), NumberStyles.None, CultureInfo.InvariantCulture, out int start) ? start : null,
            Math.Max(0, Integer(item["cached_issues_count"])),
            Text(item["images"]?["cover_md"]) ?? Text(item["cover_url"]))
        {
            Status = Text(item["status"]),
            EndYear = int.TryParse(Text(item["end_year"]), NumberStyles.None, CultureInfo.InvariantCulture, out int end) ? end : null,
        };
    }

    private static int Integer(JsonNode? node) =>
        node is not null && int.TryParse(node.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;

    private static string? Text(JsonNode? node)
    {
        string? text = node?.ToString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static DateTime? Date(JsonNode? node) =>
        DateTime.TryParse(Text(node), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var value) ? value.Date : null;
}
