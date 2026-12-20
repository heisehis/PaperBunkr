using System.Globalization;
using System.Text.Json.Nodes;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ReadingLists.Sources;

public sealed class VerseDbReadingListSource(VerseDbClient client) : IReadingListSource
{
    private const int MaxSearchPages = 20;

    public static Action<string>? Log { get; set; }

    public string SourceKey => "VerseDBLists";
    public string DisplayName => "VerseDB public lists · Data from VerseDB";
    public bool RequiresCredentials => true;
    public bool HasBrowsableCatalog => false;

    public async Task<IReadOnlyList<ArcSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var results = new List<ArcSearchResult>();
        int listed = 0;
        string shape = "no response";
        for (int page = 1; page <= MaxSearchPages; page++)
        {
            JsonObject? root = await Guard(() => client.SearchListsAsync(query.Trim(), page, cancellationToken)).ConfigureAwait(false);
            var rows = (root?["data"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
            listed += rows.Count;
            if (page == 1 && root is not null)
            {
                shape = string.Join(",", root.Select(p => p.Key));
            }

            foreach (var row in rows)
            {
                if (Text(row["status"]) is { } status && !status.Equals("published", StringComparison.OrdinalIgnoreCase)) continue;
                if (Bool(row["is_private"]) == true) continue;
                string id = Text(row["id"]) ?? string.Empty;
                string title = Text(row["title"]) ?? string.Empty;
                if (id.Length == 0 || title.Length == 0) continue;
                string owner = Text(row["user"]?["username"]) is { } username ? $"by {username}" : "VerseDB curated";
                string kind = Text(row["list_type"]) ?? Text(row["entity_type_label"]) ?? "public list";
                string deck = string.Join(" · ", new[] { kind, owner, $"{Int(row["items_count"]) ?? 0} entries", "Data from VerseDB" });
                string? slug = Text(row["slug"]);
                string url = slug is null ? $"https://versedb.com/lists/{Uri.EscapeDataString(id)}" : $"https://versedb.com/lists/{Uri.EscapeDataString(slug)}";
                results.Add(new ArcSearchResult(id, title, deck, Text(row["user"]?["username"]), Int(row["items_count"]) ?? 0, url));
            }

            int lastPage = Int(root?["meta"]?["last_page"]) ?? page;
            if (page >= lastPage || rows.Count == 0) break;
        }

        Log?.Invoke($"VerseDB list search: {results.Count} usable of {listed} listed (response: {shape})");
        return results;
    }

    public async Task<IReadOnlyList<ArcIssue>> GetArcIssuesInOrderAsync(string arcId, CancellationToken cancellationToken) =>
        (await GetArcEntriesAsync(arcId, cancellationToken).ConfigureAwait(false)).Issues;

    public async Task<ArcEntryList> GetArcEntriesAsync(string arcId, CancellationToken cancellationToken)
    {
        JsonObject? root = await Guard(() => client.GetListAsync(arcId, cancellationToken)).ConfigureAwait(false);
        JsonObject? data = root?["data"] as JsonObject;
        if (data is null) return new ArcEntryList([], ["VerseDB returned no list details."], 0);

        var entries = (data["items"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        int? reported = Int(data["items_count"]);
        var ordered = entries.Select((item, index) => (item, index, position: Int(item["position"])))
            .OrderBy(row => row.position ?? row.index + 1)
            .ToList();
        var issues = new List<ArcIssue>();
        var skipped = new List<string>();

        foreach (var (item, index, _) in ordered)
        {
            if (!string.Equals(Text(item["entity_type"]), "issues", StringComparison.OrdinalIgnoreCase)
                || item["entity"] is not JsonObject issue)
            {
                skipped.Add($"Entry {Int(item["position"])?.ToString(CultureInfo.InvariantCulture) ?? (index + 1).ToString(CultureInfo.InvariantCulture)}: non-issue item skipped.");
                continue;
            }

            JsonObject? series = issue["series"] as JsonObject;
            string seriesName = Text(series?["name"]) ?? string.Empty;
            if (seriesName.Length == 0)
            {
                skipped.Add($"Entry {Int(item["position"])?.ToString(CultureInfo.InvariantCulture) ?? (index + 1).ToString(CultureInfo.InvariantCulture)}: issue has no series name.");
                continue;
            }

            string issueId = Text(issue["id"]) ?? string.Empty;
            string number = Text(issue["issue_number"]) ?? string.Empty;
            string? releaseDate = Text(issue["release_date"]);
            int year = DateTime.TryParse(releaseDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date.Year : Int(series?["start_year"]) ?? 0;
            issues.Add(new ArcIssue(
                Series: seriesName,
                Number: number,
                Year: year,
                CoverImageUrl: Text(item["variant"]?["cover_image_url"]) ?? Text(issue["image_url"]),
                Annotation: Text(item["note"]),
                Title: Text(issue["name"]),
                VerseDbIssueId: issueId.Length == 0 ? null : issueId,
                VerseDbSeriesId: Text(series?["id"])));
        }

        return new ArcEntryList(issues, skipped, reported);
    }

    public async Task<ArcOverviewInfo?> GetArcOverviewAsync(string arcId, CancellationToken cancellationToken)
    {
        JsonObject? root = await Guard(() => client.GetListAsync(arcId, cancellationToken)).ConfigureAwait(false);
        JsonObject? data = root?["data"] as JsonObject;
        if (data is null) return null;
        string? slug = Text(data["slug"]);
        string? url = slug is null ? $"https://versedb.com/lists/{Uri.EscapeDataString(arcId)}" : $"https://versedb.com/lists/{Uri.EscapeDataString(slug)}";
        string? attribution = string.IsNullOrWhiteSpace(url) ? "Data from VerseDB" : $"Data from VerseDB · {url}";
        string? description = Text(data["description"]);
        description = string.IsNullOrWhiteSpace(description) ? attribution : $"{description}\n\n{attribution}";
        return new ArcOverviewInfo(description, null, Name: Text(data["title"]), Deck: Text(data["list_type"]));
    }

    private async Task<JsonObject?> Guard(Func<Task<JsonObject?>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (VerseDbApiException ex)
        {
            throw new ReadingListSourceException(DisplayName, ex.Message);
        }
    }

    private static string? Text(JsonNode? node)
    {
        if (node is null) return null;
        string value = node.ToString().Trim();
        return value.Length == 0 ? null : value;
    }

    private static int? Int(JsonNode? node) => int.TryParse(Text(node), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;

    private static bool? Bool(JsonNode? node) => bool.TryParse(Text(node), out bool value) ? value : null;
}
