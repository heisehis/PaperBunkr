using System.Text.Json.Nodes;
using Paperbunkr.Data.ComicVine;

namespace Paperbunkr.Data.ReadingLists.Sources;

public sealed class MetronReadingListSource(MetronClient client) : IReadingListSource
{
    private const string BaseUrl = "https://metron.cloud/api";

    private const int MaxPages = 60;

    public string SourceKey => "MetronLists";

    public string DisplayName => "Metron reading lists";

    public bool RequiresCredentials => true;

    public bool HasBrowsableCatalog => false;

    public async Task<IReadOnlyList<ArcSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var root = await GetAsync($"{BaseUrl}/reading_list/?name={Uri.EscapeDataString(query)}", cancellationToken).ConfigureAwait(false);
        var results = new List<ArcSearchResult>();
        foreach (var node in (root["results"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
        {
            if (node["id"] is null)
            {
                continue;
            }

            string? owner = (node["user"] as JsonObject)?["username"]?.GetValue<string>();
            string? type = node["list_type"]?.GetValue<string>();
            string? credit = node["attribution_source"]?.GetValue<string>();
            string deck = string.Join(" · ", new[] { type, string.IsNullOrWhiteSpace(owner) ? null : $"by {owner}", string.IsNullOrWhiteSpace(credit) ? null : $"from {credit}" }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

            results.Add(new ArcSearchResult(node["id"]!.ToString(), node["name"]?.GetValue<string>() ?? string.Empty, deck.Length == 0 ? null : deck, Publisher: null, IssueCount: 0));
        }

        return results;
    }

    public async Task<IReadOnlyList<ArcIssue>> GetArcIssuesInOrderAsync(string arcId, CancellationToken cancellationToken) =>
        (await GetArcEntriesAsync(arcId, cancellationToken).ConfigureAwait(false)).Issues;

    public async Task<ArcEntryList> GetArcEntriesAsync(string arcId, CancellationToken cancellationToken)
    {
        var issues = new List<(int Order, ArcIssue Issue)>();
        var skipped = new List<string>();
        int? reported = null;
        string? url = $"{BaseUrl}/reading_list/{Uri.EscapeDataString(arcId)}/items/";
        for (int page = 0; page < MaxPages && url is not null; page++)
        {
            var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);
            reported ??= root["count"] is JsonValue count && int.TryParse(count.ToString(), out int total) ? total : null;
            foreach (var node in (root["results"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            {
                if (node["issue"] is not JsonObject issue)
                {
                    skipped.Add($"Metron list item {node["id"]?.ToString() ?? "?"} (no issue attached)");
                    continue;
                }

                string? role = node["issue_type"]?.GetValue<string>();
                int order = node["order"] is { } o && int.TryParse(o.ToString(), out int parsed) ? parsed : issues.Count + 1;
                issues.Add((order, MetronSource.ParseArcIssue(issue) with { Annotation = string.IsNullOrWhiteSpace(role) ? null : role }));
            }

            url = root["next"]?.GetValue<string?>();
        }

        return new ArcEntryList(issues.OrderBy(i => i.Order).Select(i => i.Issue).ToList(), skipped, reported);
    }

    public async Task<ArcOverviewInfo?> GetArcOverviewAsync(string arcId, CancellationToken cancellationToken)
    {
        var detail = await GetAsync($"{BaseUrl}/reading_list/{Uri.EscapeDataString(arcId)}/", cancellationToken).ConfigureAwait(false);
        return new ArcOverviewInfo(detail["desc"]?.GetValue<string>(), detail["image"]?.GetValue<string>());
    }

    private async Task<JsonNode> GetAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SendAsync(HttpMethod.Get, url, body: null, retryTransportFailure: true, cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException ex)
        {
            throw new ReadingListSourceException(DisplayName, ex.Message);
        }
    }
}
