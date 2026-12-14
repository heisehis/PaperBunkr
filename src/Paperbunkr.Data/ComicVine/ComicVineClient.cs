using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Paperbunkr.Data.ComicVine;

public sealed record ComicVineVolume(int Id, string Name, string? Publisher, int? StartYear, int CountOfIssues, string? ImageUrl)
{
    public string? Status { get; init; }

    public string? Description { get; init; }

    public int? EndYear { get; init; }
}

public sealed record ComicVineIssue(int Id, string IssueNumber, string? Name, DateTime? StoreDate, DateTime? CoverDate, string? ImageUrl, int? VolumeId, string? CoverHash = null)
{
    public IReadOnlyList<string> AlternateCoverUrls { get; init; } = Array.Empty<string>();
}

public sealed class ComicVineException(string message, int? apiStatusCode = null, Exception? inner = null) : Exception(message, inner)
{
    public int? ApiStatusCode { get; } = apiStatusCode;

    public int? HttpStatus { get; init; }
}

public interface IComicVineClient
{
    Task<IReadOnlyList<ComicVineVolume>> SearchVolumesAsync(string query, CancellationToken cancellationToken);

    Task<IReadOnlyList<ComicVineVolume>> SearchVolumesFuzzyAsync(string query, CancellationToken cancellationToken) => SearchVolumesAsync(query, cancellationToken);

    Task<ComicVineVolume?> GetVolumeAsync(int volumeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ComicVineIssue>> GetVolumeIssuesAsync(int volumeId, CancellationToken cancellationToken);
}

public sealed class ComicVineClient : IEntityProfileSource, IEntityCatalogSource, IComicProvider, IIssueFirstSeriesSearch, IPullListSource, Scraping.IStoryArcSource
{
    private const string BaseUrl = "https://comicvine.gamespot.com/api";
    private const int PageSize = 100;
    private const int MaxPages = 50;

    private const string VolumeFields = "id,name,publisher,start_year,count_of_issues,image,description";
    private const string IssueFields = "id,issue_number,name,store_date,cover_date,image,volume,associated_images";

    private readonly string _apiKey;
    private readonly HttpClient _http;
    private readonly ComicVineRequestPriority _priority;
    private readonly ComicVineRateLimitHandler? _rateLimiter;

    public ComicVineClient(string apiKey, ComicVineRequestPriority priority = ComicVineRequestPriority.High,
        HttpClient? http = null, ComicVineRateLimitHandler? rateLimiter = null)
    {
        _apiKey = apiKey;
        _priority = priority;
        _http = http ?? ComicVineHttp.Client;
        _rateLimiter = rateLimiter ?? (http is null ? ComicVineHttp.Handler : null);
    }

    public async Task<IReadOnlyList<ComicVineVolume>> SearchVolumesAsync(string query, CancellationToken cancellationToken)
    {
        var url = Url("volumes", $"filter=name:{Uri.EscapeDataString(query)}&field_list={VolumeFields}&limit=25&sort=count_of_issues:desc");
        var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);
        return (root["results"] as JsonArray)?.Select(ParseVolume).OfType<ComicVineVolume>().ToList() ?? new List<ComicVineVolume>();
    }

    public async Task<IReadOnlyList<ComicVineVolume>> SearchVolumesFuzzyAsync(string query, CancellationToken cancellationToken)
    {
        var url = Url("search", $"resources=volume&field_list={VolumeFields}&limit={PageSize}&query={Uri.EscapeDataString(query)}");
        var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);
        return (root["results"] as JsonArray)?.Select(ParseVolume).OfType<ComicVineVolume>().ToList() ?? new List<ComicVineVolume>();
    }

    public async Task<IReadOnlyList<ComicVineVolume>> FindSeriesByIssueAsync(string seriesName, string issueNumber, int? year, CancellationToken cancellationToken)
    {
        if (year is not int y)
        {
            return Array.Empty<ComicVineVolume>();
        }

        var words = WordsOf(seriesName);
        var volumes = new Dictionary<int, ComicVineVolume>();
        int offset = 0;
        for (int page = 0; page < 3; page++)
        {
            var url = Url("issues", $"filter=issue_number:{Uri.EscapeDataString(issueNumber)},cover_date:{y}-01-01|{y + 1}-03-31&field_list=id,issue_number,volume&limit={PageSize}&offset={offset}");
            var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);
            var results = root["results"] as JsonArray;
            if (results is null || results.Count == 0)
            {
                break;
            }

            foreach (var node in results)
            {
                if (node?["volume"] is JsonObject v && v["id"] is { } idNode && int.TryParse(idNode.ToString(), out int id) && !volumes.ContainsKey(id)
                    && v["name"]?.GetValue<string>() is { } name && words.All(w => WordsOf(name).Contains(w)))
                {
                    volumes[id] = new ComicVineVolume(id, name, null, null, 0, ImageUrl: null);
                }
            }

            offset += results.Count;
            if (offset >= (root["number_of_total_results"]?.GetValue<int>() ?? 0))
            {
                break;
            }
        }

        return volumes.Values.ToList();
    }

    public async Task<IReadOnlyList<ComicVineVolume>> SearchVolumesBothEndsAsync(string query, int perEnd, CancellationToken cancellationToken)
    {
        var volumes = new Dictionary<int, ComicVineVolume>();
        int total = 0;
        async Task FetchAsync(int offset)
        {
            var url = Url("volumes", $"filter=name:{Uri.EscapeDataString(query)}&field_list={VolumeFields}&limit={PageSize}&offset={offset}");
            var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);
            total = root["number_of_total_results"]?.GetValue<int>() ?? total;
            foreach (var volume in (root["results"] as JsonArray)?.Select(ParseVolume).OfType<ComicVineVolume>() ?? Enumerable.Empty<ComicVineVolume>())
            {
                volumes.TryAdd(volume.Id, volume);
            }
        }

        await FetchAsync(0).ConfigureAwait(false);
        for (int offset = PageSize; offset < Math.Min(perEnd, total); offset += PageSize)
        {
            await FetchAsync(offset).ConfigureAwait(false);
        }

        for (int offset = Math.Max(perEnd, total - perEnd); offset < total; offset += PageSize)
        {
            await FetchAsync(offset).ConfigureAwait(false);
        }

        return volumes.Values.ToList();
    }

    private static HashSet<string> WordsOf(string text) =>
        System.Text.RegularExpressions.Regex.Split(text.ToLowerInvariant().Replace("'", string.Empty), @"[^\p{L}\p{N}]+").Where(w => w.Length > 0 && w != "the").ToHashSet();

    public async Task<IReadOnlyList<ComicVineVolume>> SearchVolumesAsync(string query, int maxResults, CancellationToken cancellationToken)
    {
        var volumes = new List<ComicVineVolume>();
        int offset = 0;

        for (int page = 0; page < 10 && volumes.Count < maxResults; page++)
        {
            int limit = Math.Min(PageSize, maxResults - volumes.Count);
            var url = Url("volumes", $"filter=name:{Uri.EscapeDataString(query)}&field_list={VolumeFields}&limit={limit}&offset={offset}&sort=count_of_issues:desc");
            var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);

            var results = root["results"] as JsonArray;
            if (results is null || results.Count == 0)
            {
                break;
            }

            volumes.AddRange(results.Select(ParseVolume).OfType<ComicVineVolume>());
            offset += results.Count;
            int total = root["number_of_total_results"]?.GetValue<int>() ?? 0;
            if (offset >= total)
            {
                break;
            }
        }

        return volumes;
    }

    public async Task<EntityProfile?> GetEntityProfileAsync(Paperbunkr.Data.Entities.ComicMetadataEntityKind kind, string externalId, CancellationToken cancellationToken)
    {
        if (EntityProfileParser.ComicVineResource(kind) is not { } resource || !int.TryParse(externalId, out int id))
        {
            return null;
        }

        try
        {
            var root = await GetAsync(Url($"{resource.Resource}/{resource.Prefix}-{id}", $"field_list={ProfileFields(kind)}"), cancellationToken).ConfigureAwait(false);
            var profile = EntityProfileParser.FromComicVine(root);
            if (profile?.FirstIssueId is not int first)
            {
                return profile;
            }

            var issue = await GetAsync(Url($"issue/4000-{first}", "field_list=volume,cover_date,issue_number"), cancellationToken).ConfigureAwait(false);
            return EntityProfileParser.DebutFromComicVine(issue) is { } debut
                ? profile with { Facts = (profile.Facts ?? Array.Empty<ProfileFact>()).Append(debut).ToList() }
                : profile;
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 101 ||
            ex.InnerException is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound })
        {
            return null;
        }
    }

    private (int Id, List<int> Ids)? _locationCredits;

    private static string ProfileFields(Paperbunkr.Data.Entities.ComicMetadataEntityKind kind) => "name,image,deck,aliases,site_detail_url" + kind switch
    {
        Paperbunkr.Data.Entities.ComicMetadataEntityKind.Character => ",real_name,origin,powers,creators,teams,character_friends,character_enemies,first_appeared_in_issue,birth",
        Paperbunkr.Data.Entities.ComicMetadataEntityKind.Team => ",characters,first_appeared_in_issue",
        Paperbunkr.Data.Entities.ComicMetadataEntityKind.Creator => ",birth",
        Paperbunkr.Data.Entities.ComicMetadataEntityKind.Location => ",first_appeared_in_issue",
        _ => string.Empty,
    };

    public async Task<CatalogPage> GetEntityIssuesAsync(Paperbunkr.Data.Entities.ComicMetadataEntityKind kind, string externalId, string? page, CancellationToken cancellationToken)
    {
        var empty = new CatalogPage(Array.Empty<CatalogItem>(), 0, null);
        if (kind != Paperbunkr.Data.Entities.ComicMetadataEntityKind.Location || !int.TryParse(externalId, out int id))
        {
            return empty;
        }

        if (_locationCredits is not { } cached || cached.Id != id)
        {
            var root = await GetAsync(Url($"location/4020-{id}", "field_list=issue_credits"), cancellationToken).ConfigureAwait(false);
            _locationCredits = cached = (id, ((root["results"]?["issue_credits"] as JsonArray) ?? new JsonArray())
                .Select(n => int.TryParse(n?["id"]?.ToString(), out int issue) ? issue : 0).Where(i => i > 0).Distinct().ToList());
        }

        var ids = cached.Ids;
        int offset = int.TryParse(page, out int from) ? from : 0;
        var batch = ids.Skip(offset).Take(PageSize).ToList();
        if (batch.Count == 0)
        {
            return empty with { Total = ids.Count };
        }

        var wanted = batch.ToHashSet();
        var found = await GetAsync(Url("issues", $"filter=id:{string.Join("|", batch)}&field_list={IssueFields}&limit={PageSize}"), cancellationToken).ConfigureAwait(false);
        var items = ((found["results"] as JsonArray) ?? new JsonArray())
            .OfType<JsonObject>()
            .Select(o => (Issue: ParseIssue(o), Series: o["volume"]?["name"]?.GetValue<string>()))
            .Where(p => p.Issue is not null && wanted.Contains(p.Issue.Id))
            .Select(p => new CatalogItem(p.Issue!.Id, p.Issue.VolumeId, p.Series ?? string.Empty, null, p.Issue.IssueNumber, p.Issue.CoverDate, p.Issue.StoreDate, p.Issue.ImageUrl))
            .ToList();
        int next = offset + batch.Count;
        return new CatalogPage(items, ids.Count, next < ids.Count ? next.ToString() : null);
    }

    public async Task<ComicVineVolume?> GetVolumeAsync(int volumeId, CancellationToken cancellationToken)
    {
        try
        {
            var root = await GetAsync(Url($"volume/4050-{volumeId}", $"field_list={VolumeFields}"), cancellationToken).ConfigureAwait(false);
            return root["results"] is JsonObject volume ? ParseVolume(volume) : null;
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 101)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ComicVineIssue>> GetVolumeIssuesAsync(int volumeId, CancellationToken cancellationToken)
    {
        var issues = new List<ComicVineIssue>();
        int offset = 0;

        for (int page = 0; page < MaxPages; page++)
        {
            var url = Url("issues", $"filter=volume:{volumeId}&field_list={IssueFields}&limit={PageSize}&offset={offset}&sort=cover_date:asc");
            var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);

            var results = root["results"] as JsonArray;
            if (results is null || results.Count == 0)
            {
                break;
            }

            issues.AddRange(results.Select(ParseIssue).OfType<ComicVineIssue>());

            offset += results.Count;
            int total = root["number_of_total_results"]?.GetValue<int>() ?? 0;
            if (offset >= total)
            {
                break;
            }
        }

        return issues;
    }

    public async Task<IReadOnlyList<PullListEntry>> GetReleasesAsync(DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var entries = new List<PullListEntry>();
        int offset = 0;
        bool hasMore = false;

        for (int page = 0; page < MaxPages; page++)
        {
            var url = Url("issues", $"filter=store_date:{from:yyyy-MM-dd}|{to:yyyy-MM-dd}&field_list={IssueFields}&limit={PageSize}&offset={offset}&sort=store_date:asc");
            var root = await GetAsync(url, cancellationToken).ConfigureAwait(false);

            hasMore = offset < (root["number_of_total_results"]?.GetValue<int>() ?? 0);
            var results = root["results"] as JsonArray;
            if (results is null || results.Count == 0)
            {
                if (hasMore)
                    throw new ComicVineException("ComicVine returned an empty release page before the advertised total; the cached list was kept.");
                break;
            }

            foreach (var node in results)
            {
                if (node is not JsonObject o || o["id"] is null || o["volume"] is not JsonObject volume || volume["id"] is null || ParseDate(o["store_date"]) is not DateTime storeDate)
                {
                    continue;
                }

                entries.Add(new PullListEntry(
                    o["id"]!.GetValue<int>(),
                    volume["id"]!.GetValue<int>(),
                    (volume["name"]?.GetValue<string>() ?? string.Empty).Trim(),
                    o["issue_number"]?.GetValue<string>()?.Trim() ?? string.Empty,
                    storeDate,
                    ParseDate(o["cover_date"]),
                    ImageUrl(o["image"])));
            }

            offset += results.Count;
            int total = root["number_of_total_results"]?.GetValue<int>() ?? 0;
            hasMore = offset < total;
            if (offset >= total)
            {
                break;
            }
        }

        if (hasMore)
            throw new ComicVineException("ComicVine returned an incomplete release list; the cached list was kept.");
        return entries;
    }

    public async Task<PullListSeriesInfo?> GetSeriesInfoAsync(int seriesId, CancellationToken cancellationToken)
    {
        var volume = await GetVolumeAsync(seriesId, cancellationToken).ConfigureAwait(false);
        return volume is null ? null : new PullListSeriesInfo(volume.Id, volume.Name, volume.Publisher, volume.StartYear, ComicVineId: null);
    }

    private static readonly IReadOnlyDictionary<string, string[]> PersonRoleMap = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["writer"] = new[] { "Writer" },
        ["penciler"] = new[] { "Penciller" },
        ["penciller"] = new[] { "Penciller" },
        ["artist"] = new[] { "Penciller", "Inker" },
        ["inker"] = new[] { "Inker" },
        ["cover"] = new[] { "CoverArtist" },
        ["editor"] = new[] { "Editor" },
        ["colorer"] = new[] { "Colorist" },
        ["colorist"] = new[] { "Colorist" },
        ["letterer"] = new[] { "Letterer" },
    };

    private const string IssueDetailFields = "id,name,issue_number,site_detail_url,cover_date,store_date,description,volume,story_arc_credits,character_credits,team_credits,location_credits,concept_credits,person_credits,associated_images";

    public async Task<IReadOnlyList<Scraping.StoryArcIssue>> GetStoryArcIssuesAsync(int storyArcId, CancellationToken cancellationToken)
    {
        var arc = await GetAsync(Url($"story_arc/4045-{storyArcId}", "field_list=id,name,issues"), cancellationToken).ConfigureAwait(false);
        var ids = ((arc["results"] as JsonObject)?["issues"] as JsonArray)?
            .OfType<JsonObject>()
            .Select(i => i["id"] is { } id && int.TryParse(id.ToString(), out int parsed) ? parsed : (int?)null)
            .OfType<int>()
            .ToList() ?? new List<int>();

        var issues = new List<Scraping.StoryArcIssue>();
        for (int i = 0; i < ids.Count; i += PageSize)
        {
            string filter = string.Join('|', ids.Skip(i).Take(PageSize));
            var page = await GetAsync(Url("issues", $"field_list=id,issue_number,store_date,cover_date&limit={PageSize}&filter=id:{filter}"), cancellationToken).ConfigureAwait(false);
            foreach (var node in (page["results"] as JsonArray) ?? new JsonArray())
            {
                if (node is JsonObject o && o["id"] is { } idNode && int.TryParse(idNode.ToString(), out int issueId))
                {
                    issues.Add(new Scraping.StoryArcIssue(issueId, o["issue_number"]?.GetValue<string>(), o["store_date"]?.GetValue<string>(), o["cover_date"]?.GetValue<string>()));
                }
            }
        }

        return issues;
    }

    public async Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken)
    {
        JsonNode root;
        try
        {
            root = await GetAsync(Url($"issue/4000-{issueId}", $"field_list={IssueDetailFields}"), cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException ex) when (ex.ApiStatusCode == 101)
        {
            return null;
        }

        return root["results"] is JsonObject results ? ParseIssueDetails(results) : null;
    }

    private static ComicVineIssueDetails ParseIssueDetails(JsonObject o)
    {
        var credits = new List<ComicVineCredit>();
        if (o["person_credits"] is JsonArray people)
        {
            foreach (var person in people.OfType<JsonObject>())
            {
                var name = person["name"]?.GetValue<string>();
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                int? personId = person["id"] is { } pid && int.TryParse(pid.ToString(), out int parsedPersonId) ? parsedPersonId : null;

                var resolvedFields = new List<string>();
                foreach (var token in (person["role"]?.GetValue<string>() ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    if (PersonRoleMap.TryGetValue(token, out var mapped))
                    {
                        foreach (var field in mapped)
                        {
                            if (!resolvedFields.Contains(field, StringComparer.OrdinalIgnoreCase))
                            {
                                resolvedFields.Add(field);
                            }
                        }
                    }
                }

                if (resolvedFields.Count == 0)
                {
                    credits.Add(new ComicVineCredit(name, null, CreatorExternalId: personId));
                }
                else
                {
                    foreach (var field in resolvedFields)
                    {
                        credits.Add(new ComicVineCredit(name, field, CreatorExternalId: personId));
                    }
                }
            }
        }

        var volume = o["volume"] as JsonObject;
        return new ComicVineIssueDetails(
            o["id"]?.GetValue<int>() ?? 0,
            volume?["id"]?.GetValue<int>() ?? 0,
            volume?["name"]?.GetValue<string>(),
            o["issue_number"]?.GetValue<string>(),
            o["name"]?.GetValue<string>(),
            o["site_detail_url"]?.GetValue<string>(),
            ParseDatePart(o["cover_date"]?.GetValue<string>()),
            ParseDatePart(o["store_date"]?.GetValue<string>()),
            StripHtml(o["description"]?.GetValue<string>()),
            IdNamesOf(o["story_arc_credits"]),
            IdNamesOf(o["character_credits"]),
            IdNamesOf(o["team_credits"]),
            IdNamesOf(o["location_credits"]),
            credits)
        {
            Concepts = IdNamesOf(o["concept_credits"]).Select(c => c.Name).ToList(),
            AlternateCoverUrls = AssociatedImageUrls(o["associated_images"]),
        };
    }

    private static IReadOnlyList<ComicVineIdName> IdNamesOf(JsonNode? array) =>
        array is JsonArray items
            ? items.OfType<JsonObject>()
                .Where(i => i["name"]?.GetValue<string>() is { Length: > 0 })
                .Select(i => new ComicVineIdName(
                    i["id"] is { } id && int.TryParse(id.ToString(), out int parsed) ? parsed : null,
                    i["name"]!.GetValue<string>()))
                .ToList()
            : new List<ComicVineIdName>();

    private static ComicVineDatePart ParseDatePart(string? date)
    {
        if (string.IsNullOrWhiteSpace(date))
        {
            return new ComicVineDatePart(null, null, null);
        }

        var segments = date.Split('-', StringSplitOptions.TrimEntries);
        int? year = segments.Length > 0 && int.TryParse(segments[0], out int y) ? y : null;
        int? month = segments.Length > 1 && int.TryParse(segments[1], out int m) ? m : null;
        int? day = segments.Length > 2 && int.TryParse(segments[2].Split(' ')[0], out int d) ? d : null;
        return new ComicVineDatePart(year, month, day);
    }

    private static string? StripHtml(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return html;
        }

        var noTags = System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ");
        var decoded = System.Net.WebUtility.HtmlDecode(noTags);
        return System.Text.RegularExpressions.Regex.Replace(decoded, @"\s+", " ").Trim();
    }

    public Paperbunkr.Data.Entities.ComicProvider Kind => Paperbunkr.Data.Entities.ComicProvider.ComicVine;

    private string Url(string path, string query) => $"{BaseUrl}/{path}/?api_key={Uri.EscapeDataString(_apiKey)}&format=json&{query}";

    internal static TimeSpan RetryDelay { get; set; } = TimeSpan.FromMilliseconds(2500);

    private async Task<JsonNode> GetAsync(string url, CancellationToken cancellationToken)
    {
        JsonNode? root = null;
        ComicVineException? lastFailure = null;

        for (int attempt = 0; attempt < 2 && root is null; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
            }

            string body;
            try
            {
                using var request = ComicVineHttp.Get(url, _priority);
                using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                lastFailure = new ComicVineException($"ComicVine request failed: {ex.Message}", inner: ex);
                continue;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                lastFailure = new ComicVineException("ComicVine did not respond in time.");
                continue;
            }

            try
            {
                root = JsonNode.Parse(body);
                if (root is null)
                {
                    lastFailure = new ComicVineException("ComicVine returned an empty response.");
                }
            }
            catch (JsonException ex)
            {
                lastFailure = new ComicVineException($"ComicVine returned an unexpected response: {ex.Message}", inner: ex);
            }
        }

        if (root is null)
        {
            throw lastFailure!;
        }

        int status = root["status_code"]?.GetValue<int>() ?? 0;
        if (status == 107)
        {
            _rateLimiter?.ReportRateLimited();
        }

        if (root is null || status != 1)
        {
            string? error = root?["error"]?.GetValue<string>();
            throw new ComicVineException(status == 100 ? "ComicVine rejected the API key." : $"ComicVine API error {status}: {error}", status);
        }

        return root;
    }

    private static ComicVineVolume? ParseVolume(JsonNode? node)
    {
        if (node is not JsonObject o || o["id"] is null)
        {
            return null;
        }

        return new ComicVineVolume(
            o["id"]!.GetValue<int>(),
            o["name"]?.GetValue<string>() ?? string.Empty,
            (o["publisher"] as JsonObject)?["name"]?.GetValue<string>(),
            ParseYear(o["start_year"]),
            o["count_of_issues"]?.GetValue<int>() ?? 0,
            ImageUrl(o["image"]))
        {
            Description = StripHtml(o["description"]?.GetValue<string>()),
        };
    }

    private static ComicVineIssue? ParseIssue(JsonNode? node)
    {
        if (node is not JsonObject o || o["id"] is null)
        {
            return null;
        }

        return new ComicVineIssue(
            o["id"]!.GetValue<int>(),
            o["issue_number"]?.GetValue<string>()?.Trim() ?? string.Empty,
            o["name"]?.GetValue<string>(),
            ParseDate(o["store_date"]),
            ParseDate(o["cover_date"]),
            ImageUrl(o["image"]),
            (o["volume"] as JsonObject)?["id"]?.GetValue<int>())
        {
            AlternateCoverUrls = AssociatedImageUrls(o["associated_images"]),
        };
    }

    private static int? ParseYear(JsonNode? node)
    {
        var text = node?.ToString();
        return text is { Length: >= 4 } && int.TryParse(text.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out int year) ? year : null;
    }

    private static DateTime? ParseDate(JsonNode? node)
    {
        var text = node?.GetValue<string>();
        return DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    private static string? ImageUrl(JsonNode? image) =>
        (image as JsonObject) is { } o ? (o["medium_url"] ?? o["small_url"])?.GetValue<string>() : null;

    private static IReadOnlyList<string> AssociatedImageUrls(JsonNode? node) =>
        node is JsonArray images
            ? images.OfType<JsonObject>()
                .Select(image => image["original_url"]?.GetValue<string>()?.Trim())
                .Where(IsHttpUrl)
                .Select(url => url!)
                .Distinct(StringComparer.Ordinal)
                .ToList()
            : Array.Empty<string>();

    private static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
