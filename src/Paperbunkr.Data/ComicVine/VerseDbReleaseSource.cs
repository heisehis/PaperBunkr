using System.Globalization;
using System.Text.Json.Nodes;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine;

public sealed class VerseDbReleaseSource(VerseDbClient client) : IPullListSource
{
    public const int PageSize = 100;
    public const int MaxPages = 60;

    public ComicProvider Kind => ComicProvider.VerseDB;

    public int Listed { get; private set; }

    public async Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var entries = new List<PullListEntry>();
        string window = $"release_date_from={from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&release_date_to={to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        Listed = 0;
        for (int page = 1; page <= MaxPages; page++)
        {
            JsonObject? response;
            try
            {
                response = await client.GetAsync($"issues?{window}&include=series&languages=en&sort=release_date&direction=asc&limit={PageSize}&page={page}", cancellationToken).ConfigureAwait(false);
            }
            catch (VerseDbApiException ex)
            {
                throw new ComicVineException(ex.Message, ex.StatusCode is { } status ? (int)status : null) { HttpStatus = ex.StatusCode is { } http ? (int)http : null };
            }

            foreach (var item in (response?["data"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            {
                Listed++;
                if (Map(item) is { } entry && entry.StoreDate >= from.Date && entry.StoreDate <= to.Date)
                {
                    entries.Add(entry);
                }
            }

            if (response?["links"]?["next"] is not { } next || string.IsNullOrWhiteSpace(next.ToString()))
            {
                break;
            }
        }

        return entries.GroupBy(e => e.IssueId).Select(g => g.First()).ToList();
    }

    public Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken) => Task.FromResult<PullListSeriesInfo?>(null);

    private static PullListEntry? Map(JsonObject item)
    {
        var series = item["series"] as JsonObject;
        int issueId = Integer(item["id"]);
        int seriesId = Integer(item["series_id"]) is var direct && direct > 0 ? direct : Integer(series?["id"]);
        string? number = Text(item["issue_number"]);
        string? name = Text(series?["display_name"]) ?? Text(series?["name"]);
        if (issueId <= 0 || seriesId <= 0 || number is null || name is null || Date(item["release_date"]) is not DateTime storeDate)
        {
            return null;
        }

        var info = new PullListSeriesInfo(seriesId, name, Text(series?["publisher_name"]),
            Integer(series?["start_year"]) is var year && year > 0 ? year : null, null, null, SeriesType(Text(series?["publication_type"])), Text(series?["status"]));
        return new PullListEntry(issueId, seriesId, name, number, storeDate, Date(item["cover_date"]),
            Text(item["images"]?["cover_md"]) ?? Text(item["cover_url"]), Date(item["foc_date"]), info);
    }

    public static string? SeriesType(string? publicationType) => publicationType switch
    {
        null => null,
        "regular_series" => "Ongoing",
        "limited_series" => "Limited Series",
        "one_shot" => "One-Shot",
        "graphic_novel" or "graphic_novel_series" => "Graphic Novel",
        "collected_edition" => "Trade Paperback",
        "special" => "Special",
        _ => publicationType,
    };

    private static int Integer(JsonNode? node) =>
        node is not null && int.TryParse(node.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;

    private static string? Text(JsonNode? node)
    {
        string? text = node?.ToString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static DateTime? Date(JsonNode? node) =>
        Text(node) is { Length: >= 10 } text && DateTime.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;
}
