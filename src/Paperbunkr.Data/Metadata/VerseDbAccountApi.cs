using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Paperbunkr.Data.Metadata;

public sealed record VerseDbWriteResult(HttpStatusCode Status, TimeSpan? RetryAfter, JsonObject? Body, int? RateLimitRemaining)
{
    public bool Succeeded => (int)Status is >= 200 and < 300;
}

public sealed record VerseDbReadStatusEntry(int IssueId, int? VariantId, DateTime? ReadAt);

public sealed record VerseDbCopyEntry(long CopyId, int IssueId, int? VariantId, float? PersonalRating);

public sealed record VerseDbPage<T>(IReadOnlyList<T> Items, bool HasNext, VerseDbWriteResult Result);

public interface IVerseDbAccountApi
{
    Task<VerseDbWriteResult> MarkReadAsync(int issueId, DateOnly? readAt, int? variantId, CancellationToken cancellationToken);

    Task<VerseDbWriteResult> AddCopyAsync(int issueId, float? personalRating, int? variantId, Guid idempotencyKey, CancellationToken cancellationToken);

    Task<VerseDbWriteResult> UpdateCopyRatingAsync(int issueId, long copyId, float personalRating, CancellationToken cancellationToken);

    Task<VerseDbWriteResult> AddToWishListAsync(int issueId, int? variantId, CancellationToken cancellationToken);

    Task<VerseDbPage<VerseDbReadStatusEntry>> ListReadStatusAsync(int page, CancellationToken cancellationToken);

    Task<VerseDbPage<VerseDbCopyEntry>> ListCollectionAsync(int page, CancellationToken cancellationToken);
}

public sealed record VerseDbPullEntry(int SeriesId, string Name, string? Publisher, int? StartYear, string? ImageUrl, string Status);

public interface IVerseDbPullListApi
{
    Task<VerseDbPage<VerseDbPullEntry>> ListPullListAsync(int page, CancellationToken cancellationToken);

    Task<VerseDbWriteResult> AddToPullListAsync(int seriesId, CancellationToken cancellationToken);

    Task<VerseDbWriteResult> RemoveFromPullListAsync(int seriesId, CancellationToken cancellationToken);
}

public sealed class VerseDbAccountClient(HttpClient httpClient, string token) : IVerseDbAccountApi, IVerseDbPullListApi
{
    private const int PerPage = 100;

    private readonly string _token = token.Trim();

    public Task<VerseDbWriteResult> MarkReadAsync(int issueId, DateOnly? readAt, int? variantId, CancellationToken cancellationToken)
    {
        var body = new JsonObject();
        if (readAt is { } date) body["read_at"] = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (variantId is > 0) body["variant_id"] = variantId;
        return SendAsync(HttpMethod.Post, $"issues/{issueId}/read-status", body, null, cancellationToken);
    }

    public Task<VerseDbWriteResult> AddCopyAsync(int issueId, float? personalRating, int? variantId, Guid idempotencyKey, CancellationToken cancellationToken)
    {
        var body = new JsonObject();
        if (personalRating is { } rating) body["personal_rating"] = rating;
        if (variantId is > 0) body["variant_id"] = variantId;
        return SendAsync(HttpMethod.Post, $"issues/{issueId}/collection", body, idempotencyKey, cancellationToken);
    }

    public Task<VerseDbWriteResult> UpdateCopyRatingAsync(int issueId, long copyId, float personalRating, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["personal_rating"] = personalRating };
        return SendAsync(HttpMethod.Patch, $"issues/{issueId}/collection?collection_item_id={copyId}", body, null, cancellationToken);
    }

    public Task<VerseDbWriteResult> AddToWishListAsync(int issueId, int? variantId, CancellationToken cancellationToken)
    {
        var body = new JsonObject();
        if (variantId is > 0) body["variant_id"] = variantId;
        return SendAsync(HttpMethod.Post, $"issues/{issueId}/wishlist", body, null, cancellationToken);
    }

    public async Task<VerseDbPage<VerseDbReadStatusEntry>> ListReadStatusAsync(int page, CancellationToken cancellationToken)
    {
        var result = await SendAsync(HttpMethod.Get, $"user/read-status?per_page={PerPage}&page={Math.Max(1, page)}", null, null, cancellationToken).ConfigureAwait(false);
        var items = new List<VerseDbReadStatusEntry>();
        foreach (var node in (result.Body?["data"] as JsonArray) ?? new JsonArray())
        {
            if (node is not JsonObject entry || Int(entry["readable_id"]) is not int issueId) continue;
            items.Add(new VerseDbReadStatusEntry(issueId, Int(entry["variant_id"]), Date(entry["read_at"])));
        }

        return new VerseDbPage<VerseDbReadStatusEntry>(items, HasNext(result.Body), result);
    }

    public async Task<VerseDbPage<VerseDbCopyEntry>> ListCollectionAsync(int page, CancellationToken cancellationToken)
    {
        var result = await SendAsync(HttpMethod.Get, $"user/collections?per_page={PerPage}&page={Math.Max(1, page)}", null, null, cancellationToken).ConfigureAwait(false);
        var items = new List<VerseDbCopyEntry>();
        foreach (var node in (result.Body?["data"] as JsonArray) ?? new JsonArray())
        {
            if (node is not JsonObject entry || Long(entry["id"]) is not long copyId || Int(entry["collectable_id"]) is not int issueId) continue;
            items.Add(new VerseDbCopyEntry(copyId, issueId, Int(entry["variant_id"]), Float(entry["personal_rating"])));
        }

        return new VerseDbPage<VerseDbCopyEntry>(items, HasNext(result.Body), result);
    }

    public async Task<VerseDbPage<VerseDbPullEntry>> ListPullListAsync(int page, CancellationToken cancellationToken)
    {
        var result = await SendAsync(HttpMethod.Get, $"user/pull-list?per_page={PerPage}&page={Math.Max(1, page)}", null, null, cancellationToken).ConfigureAwait(false);
        var items = new List<VerseDbPullEntry>();
        foreach (var node in (result.Body?["data"] as JsonArray) ?? new JsonArray())
        {
            if (node is not JsonObject entry || Int(entry["series_id"]) is not int seriesId) continue;
            var series = entry["series"] as JsonObject;
            string name = entry["series_name"]?.ToString() ?? series?["display_name"]?.ToString() ?? series?["name"]?.ToString() ?? string.Empty;
            items.Add(new VerseDbPullEntry(
                seriesId,
                name,
                entry["publisher_name"]?.ToString() ?? series?["publisher_name"]?.ToString(),
                Int(series?["start_year"]),
                entry["series_images"]?["cover_md"]?.ToString() ?? entry["series_cover_url"]?.ToString(),
                entry["status"]?.ToString() ?? "active"));
        }

        return new VerseDbPage<VerseDbPullEntry>(items, HasNext(result.Body), result);
    }

    public Task<VerseDbWriteResult> AddToPullListAsync(int seriesId, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, "pull-list/items", new JsonObject { ["series_id"] = seriesId }, null, cancellationToken);

    public Task<VerseDbWriteResult> RemoveFromPullListAsync(int seriesId, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"pull-list/items/{seriesId}", null, null, cancellationToken);

    private async Task<VerseDbWriteResult> SendAsync(HttpMethod method, string relativePath, JsonObject? body, Guid? idempotencyKey, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(new Uri(VerseDbClient.ApiBase, UriKind.Absolute), relativePath));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (idempotencyKey is { } key) request.Headers.Add("Idempotency-Key", key.ToString());
        if (body is not null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            JsonObject? parsed = null;
            if (text.Length > 0)
            {
                try { parsed = JsonNode.Parse(text) as JsonObject; }
                catch (System.Text.Json.JsonException) { parsed = null; }
            }

            int? remaining = response.Headers.TryGetValues("X-RateLimit-Remaining", out var values)
                && int.TryParse(values.FirstOrDefault(), out int parsedRemaining) ? parsedRemaining : null;
            return new VerseDbWriteResult(response.StatusCode, response.Headers.RetryAfter?.Delta, parsed, remaining);
        }
        catch (HttpRequestException)
        {
            return new VerseDbWriteResult(HttpStatusCode.ServiceUnavailable, null, null, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new VerseDbWriteResult(HttpStatusCode.RequestTimeout, null, null, null);
        }
    }

    private static bool HasNext(JsonObject? body) => body?["links"] is JsonObject links && links["next"] is { } next && !string.IsNullOrWhiteSpace(next.ToString());

    private static int? Int(JsonNode? node) => node is not null && int.TryParse(node.ToString(), out int value) ? value : null;

    private static long? Long(JsonNode? node) => node is not null && long.TryParse(node.ToString(), out long value) ? value : null;

    private static float? Float(JsonNode? node) => node is not null
        && float.TryParse(node.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value) ? value : null;

    private static DateTime? Date(JsonNode? node) => node is not null
        && DateTime.TryParse(node.ToString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var value) ? value : null;
}
