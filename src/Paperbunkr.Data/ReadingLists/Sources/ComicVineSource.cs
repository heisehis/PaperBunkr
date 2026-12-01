using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Paperbunkr.Data.ComicVine;

namespace Paperbunkr.Data.ReadingLists.Sources;

public sealed class ComicVineSource : IReadingListSource
{
    private const string BaseUrl = "https://comicvine.gamespot.com/api";
    private const int BatchChunkSize = 40;

    private static HttpClient Http => ComicVineHttp.Client;

    private readonly string _apiKey;

    public ComicVineSource(string apiKey)
    {
        _apiKey = apiKey;
    }

    public string SourceKey => "ComicVine";
    public string DisplayName => "ComicVine";
    public bool RequiresCredentials => true;
    public bool HasBrowsableCatalog => false;

    public async Task<IReadOnlyList<ArcSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        string url = $"{BaseUrl}/story_arcs/?api_key={Uri.EscapeDataString(_apiKey)}&format=json" +
                      $"&filter=name:{Uri.EscapeDataString(query)}" +
                      "&field_list=id,name,deck,publisher,count_of_issue_appearances&limit=20";

        var root = await GetJsonAsync(url, cancellationToken).ConfigureAwait(false);
        var results = root?["results"]?.AsArray() ?? new JsonArray();

        var list = new List<ArcSearchResult>();
        foreach (var node in results)
        {
            if (node is null)
            {
                continue;
            }

            list.Add(new ArcSearchResult(
                Id: node["id"]!.ToString(),
                Name: node["name"]?.GetValue<string>() ?? string.Empty,
                Deck: node["deck"]?.GetValue<string>(),
                Publisher: node["publisher"]?["name"]?.GetValue<string>(),
                IssueCount: node["count_of_issue_appearances"]?.GetValue<int>() ?? 0));
        }

        return list;
    }

    public async Task<IReadOnlyList<ArcIssue>> GetArcIssuesInOrderAsync(string arcId, CancellationToken cancellationToken) =>
        (await GetArcEntriesAsync(arcId, cancellationToken).ConfigureAwait(false)).Issues;

    public async Task<ArcEntryList> GetArcEntriesAsync(string arcId, CancellationToken cancellationToken)
    {
        string detailUrl = $"{BaseUrl}/story_arc/4045-{Uri.EscapeDataString(arcId)}/?api_key={Uri.EscapeDataString(_apiKey)}" +
                            "&format=json&field_list=id,name,issues";
        var detailRoot = await GetJsonAsync(detailUrl, cancellationToken).ConfigureAwait(false);
        var issueStubs = detailRoot?["results"]?["issues"]?.AsArray() ?? new JsonArray();

        var orderedIds = issueStubs
            .Where(s => s is not null)
            .Select(s => s!["id"]!.GetValue<int>())
            .ToList();

        if (orderedIds.Count == 0)
        {
            return new ArcEntryList(Array.Empty<ArcIssue>(), Array.Empty<string>(), 0);
        }

        var detailsById = new Dictionary<int, ArcIssue>();
        foreach (var chunk in Chunk(orderedIds, BatchChunkSize))
        {
            string idsParam = string.Join("|", chunk);
            string issuesUrl = $"{BaseUrl}/issues/?api_key={Uri.EscapeDataString(_apiKey)}&format=json" +
                                $"&filter=id:{idsParam}" +
                                "&field_list=id,issue_number,volume,cover_date,store_date,image,name,deck" +
                                $"&limit={BatchChunkSize}";

            var issuesRoot = await GetJsonAsync(issuesUrl, cancellationToken).ConfigureAwait(false);
            foreach (var node in issuesRoot?["results"]?.AsArray() ?? new JsonArray())
            {
                if (node is null)
                {
                    continue;
                }

                detailsById[node["id"]!.GetValue<int>()] = ParseArcIssue(node);
            }
        }

        var issues = orderedIds.Where(detailsById.ContainsKey).Select(id => detailsById[id]).ToList();
        var missing = orderedIds.Where(id => !detailsById.ContainsKey(id)).Select(id => $"ComicVine issue {id} (no details returned)").ToList();
        return new ArcEntryList(issues, missing, orderedIds.Count);
    }

    public static ArcIssue ParseArcIssue(JsonNode node)
    {
        string? coverDate = node["cover_date"]?.GetValue<string>();
        string? storeDate = node["store_date"]?.GetValue<string>();
        return new ArcIssue(
            Series: node["volume"]?["name"]?.GetValue<string>() ?? string.Empty,
            Number: node["issue_number"]?.GetValue<string>() ?? string.Empty,
            Year: ParseYearFromDate(coverDate) ?? ParseYearFromDate(storeDate) ?? 0,
            CoverImageUrl: node["image"]?["small_url"]?.GetValue<string>(),
            Title: NullIfBlank(node["name"]?.GetValue<string>()),
            Summary: NullIfBlank(node["deck"]?.GetValue<string>()),
            ComicVineIssueId: NullIfBlank(node["id"]?.ToString()),
            ComicVineSeriesId: NullIfBlank(node["volume"]?["id"]?.ToString()), StoreDate: storeDate, CoverDate: coverDate);
    }

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public async Task<ArcOverviewInfo?> GetArcOverviewAsync(string arcId, CancellationToken cancellationToken)
    {
        string url = $"{BaseUrl}/story_arc/4045-{Uri.EscapeDataString(arcId)}/?api_key={Uri.EscapeDataString(_apiKey)}" +
                      "&format=json&field_list=name,deck,description,image";
        var root = await GetJsonAsync(url, cancellationToken).ConfigureAwait(false);
        var result = root?["results"];
        if (result is null)
        {
            return null;
        }

        string? description = result["description"]?.GetValue<string>();
        description = string.IsNullOrEmpty(description) ? result["deck"]?.GetValue<string>() : StripHtml(description);

        return new ArcOverviewInfo(description, result["image"]?["medium_url"]?.GetValue<string>(),
            Name: result["name"]?.GetValue<string>(), Deck: result["deck"]?.GetValue<string>());
    }

    private static string StripHtml(string html)
    {
        string text = Regex.Replace(html, @"<br\s*/?>|</p>|</h[1-6]>|</li>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", string.Empty);
        text = System.Net.WebUtility.HtmlDecode(text);
        return Regex.Replace(text, "\n{3,}", "\n\n").Trim();
    }

    private static int? ParseYearFromDate(string? date)
    {
        if (!string.IsNullOrEmpty(date) && date.Length >= 4 && int.TryParse(date.AsSpan(0, 4), out int year))
        {
            return year;
        }
        return null;
    }

    private static IEnumerable<List<int>> Chunk(List<int> source, int chunkSize)
    {
        for (int i = 0; i < source.Count; i += chunkSize)
        {
            yield return source.GetRange(i, Math.Min(chunkSize, source.Count - i));
        }
    }

    private async Task<JsonNode?> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        string body;
        try
        {
            using var response = await Http.SendAsync(ComicVineHttp.Get(url), cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new ReadingListSourceException(DisplayName, $"ComicVine request failed: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ReadingListSourceException(DisplayName, "ComicVine did not respond within 20 seconds.");
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(body);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new ReadingListSourceException(DisplayName, $"ComicVine returned an unexpected response: {ex.Message}");
        }

        int statusCode = root?["status_code"]?.GetValue<int>() ?? 0;
        if (statusCode == 107)
        {
            ComicVineHttp.Handler.ReportRateLimited();
        }

        if (statusCode != 1)
        {
            string? error = root?["error"]?.GetValue<string>();
            throw new ReadingListSourceException(DisplayName, $"ComicVine API error {statusCode}: {error}");
        }

        return root;
    }
}
