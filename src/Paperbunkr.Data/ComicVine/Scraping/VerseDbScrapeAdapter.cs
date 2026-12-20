using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed class VerseDbScrapeAdapter(VerseDbClient client) : IScrapeComicVine, IScrapeIssueFirstSearch, IComicIssueLookup, IScrapeIsbnIssueLookup, IScrapeIdentifierSeriesSearch
{
    private const int IssueFirstSeriesLimit = 8;
    private const int IdentifierIssueLimit = 12;

    public async Task<IReadOnlyList<ComicVineVolumeSearchResult>> SearchVolumesAsync(string query, int page = 1, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<ComicVineVolumeSearchResult>();

        JsonObject? response = await InvokeAsync(() => client.SearchSeriesAsync(query.Trim(), Math.Max(1, page), 50, cancellationToken)).ConfigureAwait(false);
        return Items(response)
            .Select(MapSeriesSearch)
            .Where(result => result is not null)
            .Cast<ComicVineVolumeSearchResult>()
            .ToList();
    }

    public async Task<ComicVineVolumeDetails?> GetVolumeDetailsAsync(int volumeId, CancellationToken cancellationToken = default)
    {
        if (volumeId <= 0) return null;
        JsonObject? response = await InvokeAsync(() => client.GetSeriesAsync(Id(volumeId), cancellationToken)).ConfigureAwait(false);
        JsonObject? data = response?["data"] as JsonObject;
        if (data is null) return null;

        ComicVineVolumeSearchResult? mapped = MapSeriesSearch(data);
        return mapped is null
            ? null
            : new ComicVineVolumeDetails(mapped.Id, mapped.Name, mapped.StartYear, mapped.Publisher,
                mapped.CountOfIssues, mapped.ImageUrl, mapped.Status, FirstText(data["description"], data["desc"]));
    }

    public async Task<IReadOnlyList<ComicVineIssueSummary>> SearchIssuesAsync(int volumeId, int page = 1, CancellationToken cancellationToken = default)
    {
        if (volumeId <= 0) return Array.Empty<ComicVineIssueSummary>();
        JsonObject? response = await InvokeAsync(() => client.SearchSeriesIssuesAsync(volumeId, page: Math.Max(1, page), limit: 100, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return Items(response).Select(MapIssueSummary).Where(issue => issue is not null).Cast<ComicVineIssueSummary>().ToList();
    }

    public async Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken = default)
    {
        if (issueId <= 0) return null;
        JsonObject? response = await InvokeAsync(() => client.GetIssueAsync(Id(issueId), cancellationToken)).ConfigureAwait(false);
        return response?["data"] is JsonObject data ? MapIssueDetails(data) : null;
    }

    public async Task<IReadOnlyList<ComicVineVolumeSearchResult>> FindSeriesByIssueAsync(
        string seriesName, string issueNumber, int? year, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(seriesName) || string.IsNullOrWhiteSpace(issueNumber))
            return Array.Empty<ComicVineVolumeSearchResult>();

        JsonObject? response = await InvokeAsync(() => client.SearchSeriesAsync(seriesName.Trim(), page: 1, limit: 50, cancellationToken: cancellationToken)).ConfigureAwait(false);
        var candidates = Items(response)
            .Select(MapSeriesSearch)
            .Where(series => series is not null)
            .Cast<ComicVineVolumeSearchResult>()
            .OrderBy(series => YearDistance(series.StartYear, year))
            .Take(IssueFirstSeriesLimit)
            .ToList();

        var matches = new List<ComicVineVolumeSearchResult>();
        foreach (ComicVineVolumeSearchResult series in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool foundIssue = false;
            for (int page = 1; page <= 5; page++)
            {
                JsonObject? issueResponse = await InvokeAsync(() => client.SearchSeriesIssuesAsync(series.Id, issueNumber.Trim(), page, 100, cancellationToken)).ConfigureAwait(false);
                var issues = Items(issueResponse).ToList();
                if (issues.Any(issue => SameIssueNumber(Text(issue["issue_number"]), issueNumber)))
                {
                    foundIssue = true;
                    break;
                }

                if (issues.Count < 100) break;
            }

            if (foundIssue)
                matches.Add(series);
        }

        return matches;
    }

    public Task<VerseDbBarcodeLookupResult> LookupUpcAsync(string upc, CancellationToken cancellationToken = default) =>
        LookupBarcodeAsync(upc, isIsbn: false, cancellationToken);

    public Task<VerseDbBarcodeLookupResult> LookupIsbnAsync(string isbn, CancellationToken cancellationToken = default) =>
        LookupBarcodeAsync(isbn, isIsbn: true, cancellationToken);

    public async Task<VerseDbBarcodeLookupResult> LookupBarcodeAsync(
        string barcode, bool isIsbn, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(barcode)) return new VerseDbBarcodeLookupResult(VerseDbLookupStatus.NotFound, Array.Empty<VerseDbBarcodeMatch>());

        VerseDbLookupResponse response = await InvokeAsync(() => isIsbn
            ? client.LookupIsbnAsync(barcode.Trim(), cancellationToken)
            : client.LookupUpcAsync(barcode.Trim(), cancellationToken)).ConfigureAwait(false);

        return new VerseDbBarcodeLookupResult(response.Status, LookupItems(response.Body, response.Status)
            .Select(MapBarcodeMatch)
            .Where(match => match is not null)
            .Cast<VerseDbBarcodeMatch>()
            .ToList());
    }

    public async Task<IReadOnlyList<ComicIssueHit>> FindIssuesByUpcAsync(string upc, CancellationToken cancellationToken)
    {
        VerseDbBarcodeLookupResult result = await LookupUpcAsync(upc, cancellationToken).ConfigureAwait(false);
        return result.Matches.Where(issue => issue.SeriesId is > 0)
            .Select(issue => new ComicIssueHit(issue.IssueId, issue.SeriesId!.Value)).ToList();
    }

    public async Task<IReadOnlyList<ComicIssueHit>> FindIssuesByIsbnAsync(string isbn, CancellationToken cancellationToken = default)
    {
        VerseDbBarcodeLookupResult result = await LookupIsbnAsync(isbn, cancellationToken).ConfigureAwait(false);
        return result.Matches.Where(issue => issue.SeriesId is > 0)
            .Select(issue => new ComicIssueHit(issue.IssueId, issue.SeriesId!.Value)).ToList();
    }

    public async Task<ScrapeIdentifierSearchResult> FindSeriesByIdentifiersAsync(
        string? linkedIssueId, string? upc, string? isbn, CancellationToken cancellationToken = default)
    {
        var issueIds = new List<int>();
        if (int.TryParse(linkedIssueId, NumberStyles.None, CultureInfo.InvariantCulture, out int storedId) && storedId > 0)
        {
            issueIds.Add(storedId);
        }

        bool ambiguous = false;
        if (issueIds.Count == 0 && !string.IsNullOrWhiteSpace(upc))
        {
            VerseDbBarcodeLookupResult upcResult = await LookupUpcAsync(upc, cancellationToken).ConfigureAwait(false);
            ambiguous |= upcResult.Status == VerseDbLookupStatus.MultipleMatches || upcResult.Matches.Count > 1;
            issueIds.AddRange(upcResult.Matches.Select(match => match.IssueId));
        }
        if (issueIds.Count == 0 && !string.IsNullOrWhiteSpace(isbn))
        {
            VerseDbBarcodeLookupResult isbnResult = await LookupIsbnAsync(isbn, cancellationToken).ConfigureAwait(false);
            ambiguous |= isbnResult.Status == VerseDbLookupStatus.MultipleMatches || isbnResult.Matches.Count > 1;
            issueIds.AddRange(isbnResult.Matches.Select(match => match.IssueId));
        }

        if (issueIds.Distinct().Count() > 1) ambiguous = true;

        var volumes = new Dictionary<int, ComicVineVolumeSearchResult>();
        foreach (int issueId in issueIds.Where(id => id > 0).Distinct().Take(IdentifierIssueLimit))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ComicVineIssueDetails? details = await GetIssueDetailsAsync(issueId, cancellationToken).ConfigureAwait(false);
            if (details is null || details.VolumeId <= 0 || volumes.ContainsKey(details.VolumeId)) continue;
            if (await GetVolumeDetailsAsync(details.VolumeId, cancellationToken).ConfigureAwait(false) is { } volume)
            {
                volumes[volume.Id] = new ComicVineVolumeSearchResult(volume.Id, volume.Name, volume.StartYear, volume.Publisher,
                    volume.CountOfIssues, volume.ImageUrl, volume.Status, volume.Description);
            }
        }

        return new ScrapeIdentifierSearchResult(volumes.Values.ToList(), ambiguous);
    }

    public Task<IReadOnlyList<ComicIssueHit>> FindIssuesByComicVineIdAsync(int comicVineIssueId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ComicIssueHit>>(Array.Empty<ComicIssueHit>());

    private static ComicVineVolumeSearchResult? MapSeriesSearch(JsonObject item)
    {
        int id = Integer(item["id"]);
        string name = FirstText(item["display_name"], item["name"], item["original_name"]);
        if (id <= 0 || name.Length == 0) return null;

        return new ComicVineVolumeSearchResult(
            id,
            name,
            OptionalText(item["start_year"]),
            FirstOptionalText(item["publisher_name"], item["publisher"]?["name"]),
            PositiveInteger(item["cached_issues_count"]),
            FirstOptionalText(item["images"]?["cover_md"], item["cover_url"]),
            OptionalText(item["status"]),
            FirstOptionalText(item["description"], item["desc"]),
            NullableInteger(item["end_year"]));
    }

    private static ComicVineIssueSummary? MapIssueSummary(JsonObject item)
    {
        int id = Integer(item["id"]);
        if (id <= 0) return null;
        return new ComicVineIssueSummary(
            id,
            OptionalText(item["issue_number"]),
            OptionalText(item["name"]),
            FirstOptionalText(item["images"]?["cover_md"], item["cover_url"]));
    }

    private static ComicVineIssueDetails? MapIssueDetails(JsonObject item)
    {
        int id = Integer(item["id"]);
        if (id <= 0) return null;

        JsonObject? series = item["series"] as JsonObject;
        int seriesId = Integer(item["series_id"] ?? series?["id"]);
        string? seriesName = OptionalText(series?["display_name"] ?? series?["name"]);
        string? release = OptionalText(item["release_date"]);
        string? cover = OptionalText(item["cover_date"]);
        string? slug = OptionalText(item["slug"]);

        var credits = Objects(item["creators"])
            .Select(creator =>
            {
                string name = OptionalText(creator["name"]) ?? string.Empty;
                return string.IsNullOrWhiteSpace(name)
                    ? null
                    : new ComicVineCredit(name, OptionalText(creator["role"]), NullableInteger(creator["id"]));
            })
            .Where(credit => credit is not null)
            .Cast<ComicVineCredit>()
            .ToList();

        return new ComicVineIssueDetails(
            id,
            seriesId,
            seriesName,
            OptionalText(item["issue_number"]),
            OptionalText(item["name"]),
            slug is null ? null : $"https://versedb.com/issues/{Uri.EscapeDataString(slug)}",
            ToDatePart(cover),
            ToDatePart(release),
            FirstOptionalText(item["solicitation"], item["description"]),
            MapNamedIds(item["story_arcs"]),
            MapNamedIds(item["characters"]),
            MapNamedIds(item["teams"]),
            Array.Empty<ComicVineIdName>(),
            credits,
            Universes: MapNamedIds(item["universes"]),
            AgeRating: OptionalText(item["content_rating_label"]),
            Isbn: OptionalText(item["isbn"]),
            Upc: OptionalText(item["upc"]),
            AverageRating: Decimal(item["average_rating"]),
            RatingCount: NullableInteger(item["review_count"]),
            Imprint: FirstOptionalText(item["imprint"]?["name"], series?["imprint"]?["name"]))
        {
            ComicVineId = null,
            SeriesSortName = seriesName,
        };
    }

    private static IEnumerable<JsonObject> Items(JsonObject? response) => Objects(response?["data"]);

    private static IEnumerable<JsonObject> LookupItems(JsonObject? body, VerseDbLookupStatus status)
    {
        if (body is null) yield break;
        if (body["data"] is JsonObject single)
        {
            yield return single;
            yield break;
        }

        if (status == VerseDbLookupStatus.MultipleMatches)
        {
            foreach (JsonObject item in Objects(body["matches"]))
            {
                yield return new JsonObject
                {
                    ["id"] = item["issue_id"]?.DeepClone(),
                    ["series_id"] = item["series_id"]?.DeepClone(),
                    ["series_name"] = item["series_name"]?.DeepClone(),
                    ["issue_number"] = item["issue_number"]?.DeepClone(),
                    ["cover_url"] = item["cover_url"]?.DeepClone(),
                    ["variants"] = item["variants"]?.DeepClone(),
                };
            }
        }
    }

    private static VerseDbBarcodeMatch? MapBarcodeMatch(JsonObject item)
    {
        int issueId = Integer(item["id"]);
        if (issueId <= 0) return null;
        var variants = Objects(item["variants"])
            .Select(variant => new VerseDbBarcodeVariant(
                NullableInteger(variant["variant_id"]),
                OptionalText(variant["variant_name"]),
                OptionalText(variant["cover_url"]),
                OptionalText(variant["upc"]),
                OptionalText(variant["isbn"])))
            .ToList();
        return new VerseDbBarcodeMatch(issueId, NullableInteger(item["series_id"]),
            FirstOptionalText(item["series"]?["name"], item["series_name"]),
            OptionalText(item["issue_number"]), OptionalText(item["name"]),
            FirstOptionalText(item["images"]?["cover_md"], item["cover_url"]), variants);
    }

    private static IEnumerable<JsonObject> Objects(JsonNode? node) =>
        node is JsonArray array ? array.OfType<JsonObject>() : Enumerable.Empty<JsonObject>();

    private static IReadOnlyList<ComicVineIdName> MapNamedIds(JsonNode? node) => Objects(node)
        .Select(item =>
        {
            string name = OptionalText(item["name"]) ?? string.Empty;
            return name.Length == 0 ? null : new ComicVineIdName(NullableInteger(item["id"]), name);
        })
        .Where(value => value is not null)
        .Cast<ComicVineIdName>()
        .ToList();

    private static ComicVineDatePart ToDatePart(string? value) => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTime date)
        ? new ComicVineDatePart(date.Year, date.Month, date.Day)
        : new ComicVineDatePart(null, null, null);

    private static bool SameIssueNumber(string candidate, string wanted) =>
        string.Equals(NormalizeIssueNumber(candidate), NormalizeIssueNumber(wanted), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeIssueNumber(string value) => value.Trim().TrimStart('#').Trim();

    private static int YearDistance(string? candidate, int? wanted) =>
        wanted is null || !int.TryParse(candidate, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year)
            ? int.MaxValue
            : Math.Abs(year - wanted.Value);

    private static string Id(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(JsonNode? value) => OptionalText(value) ?? string.Empty;

    private static string FirstText(params JsonNode?[] values) =>
        values.Select(OptionalText).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static string? FirstOptionalText(params JsonNode?[] values) =>
        values.Select(OptionalText).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string? OptionalText(JsonNode? value)
    {
        if (value is null) return null;
        try { return value.GetValue<string>(); }
        catch (InvalidOperationException) { return value.ToString(); }
    }

    private static int Integer(JsonNode? value) => NullableInteger(value) ?? 0;

    private static int? PositiveInteger(JsonNode? value)
    {
        int? parsed = NullableInteger(value);
        return parsed is > 0 ? parsed : null;
    }

    private static int? NullableInteger(JsonNode? value) =>
        int.TryParse(OptionalText(value), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;

    private static double? Decimal(JsonNode? value) =>
        double.TryParse(OptionalText(value), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : null;

    private static async Task<T> InvokeAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (VerseDbApiException ex)
        {
            int? apiCode = ex.StatusCode switch
            {
                HttpStatusCode.Unauthorized => 100,
                HttpStatusCode.TooManyRequests => 107,
                _ => null,
            };
            throw new ComicVineException(ex.Message, apiCode, ex)
            {
                HttpStatus = ex.StatusCode is { } status ? (int)status : null,
            };
        }
    }
}

public sealed record VerseDbBarcodeLookupResult(VerseDbLookupStatus Status, IReadOnlyList<VerseDbBarcodeMatch> Matches);

public sealed record VerseDbBarcodeMatch(
    int IssueId,
    int? SeriesId,
    string? SeriesName,
    string? IssueNumber,
    string? Title,
    string? CoverUrl,
    IReadOnlyList<VerseDbBarcodeVariant> Variants);

public sealed record VerseDbBarcodeVariant(int? VariantId, string? Name, string? CoverUrl, string? Upc, string? Isbn);
