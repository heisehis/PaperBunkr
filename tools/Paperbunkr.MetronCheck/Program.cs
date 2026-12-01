using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;

string arcName = args.Length > 0 ? args[0] : "Civil War";
string eventName = args.Length > 1 ? args[1] : "Civil War";
string universeName = args.Length > 2 ? args[2] : "Earth-616";
string outDir = Path.Combine(Path.GetTempPath(), "paperbunkr-metron-check");
Directory.CreateDirectory(outDir);

var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
    .UseSqlite($"Data Source={PaperbunkrDbContext.GetDefaultDatabasePath()};Mode=ReadOnly")
    .Options;
MetronAuth? auth;
using (var context = new PaperbunkrDbContext(options))
{
    auth = MetronAuth.Load(context);
}

if (auth is null)
{
    Console.WriteLine("No Metron login saved in Paperbunkr (Preferences > Connections). Nothing checked.");
    return 1;
}

var client = new MetronClient(auth, ComicVineRequestPriority.High);
using var raw = new HttpClient { BaseAddress = new Uri("https://metron.cloud/api/") };
raw.DefaultRequestHeaders.Authorization = auth.Header();
raw.DefaultRequestHeaders.UserAgent.ParseAdd("Paperbunkr (comic library manager)");
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(15));
var ct = cts.Token;
int failures = 0;
var lastRaw = DateTime.MinValue;

async Task<string> GetRaw(string relativeUrl)
{
    for (int attempt = 0; ; attempt++)
    {
        var wait = lastRaw + TimeSpan.FromSeconds(3) - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, ct);
        }

        using var response = await raw.GetAsync(relativeUrl, ct);
        lastRaw = DateTime.UtcNow;
        if ((int)response.StatusCode == 429 && attempt < 4)
        {
            var retryAfter = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(30);
            Console.WriteLine($"       Metron asked to slow down; waiting {retryAfter.TotalSeconds:F0} s...");
            await Task.Delay(retryAfter, ct);
            continue;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }
}

async Task<JsonNode?> Dump(string relativeUrl, string file)
{
    string body = await GetRaw(relativeUrl);
    await File.WriteAllTextAsync(Path.Combine(outDir, file), body, ct);
    return JsonNode.Parse(body);
}

void Report(string check, bool ok, string detail)
{
    if (!ok)
    {
        failures++;
    }

    Console.WriteLine($"[{(ok ? "OK  " : "FAIL")}] {check}: {detail}");
}

async Task Run(string check, Func<Task> body)
{
    try
    {
        await body();
    }
    catch (Exception ex)
    {
        Report(check, false, $"{ex.GetType().Name}: {ex.Message}");
    }
}

await Run("arc issue_list", async () =>
{
    var search = await Dump($"arc/?name={Uri.EscapeDataString(arcName)}", "arc-search.json");
    int? arcId = search?["results"]?.AsArray().FirstOrDefault()?["id"]?.GetValue<int>();
    if (arcId is null)
    {
        Report("arc issue_list", false, $"no arc named '{arcName}'");
        return;
    }

    await Dump($"arc/{arcId}/issue_list/", "arc-issue-list.json");
    var issues = await client.GetStoryArcIssuesAsync(arcId.Value, ct);
    var withDates = issues.Count(i => i.StoreDate is not null || i.CoverDate is not null);
    Report("arc issue_list", issues.Count > 0 && withDates > 0,
        $"arc {arcId}: {issues.Count} issues parsed, {withDates} with a date; first: {string.Join(", ", issues.Take(3))}");
});

await Run("reading_list event", async () =>
{
    var search = await Dump($"reading_list/?list_type=EVENT&name={Uri.EscapeDataString(eventName)}", "reading-list-search.json");
    int? listId = search?["results"]?.AsArray().FirstOrDefault()?["id"]?.GetValue<int>();
    if (listId is not null)
    {
        await Dump($"reading_list/{listId}/", "reading-list-detail.json");
    }

    var info = await client.FindEventListAsync(eventName, ct);
    Report("reading_list event", info is not null, info?.ToString() ?? $"no EVENT reading list for '{eventName}'");
});

await Run("reading_list previous/next", async () =>
{
    var lists = await Dump("reading_list/?list_type=EVENT", "reading-list-events.json");
    foreach (var item in lists?["results"]?.AsArray().Take(12) ?? Enumerable.Empty<JsonNode?>())
    {
        int? id = item?["id"]?.GetValue<int>();
        string? name = item?["name"]?.GetValue<string>();
        if (id is null || name is null)
        {
            continue;
        }

        string body = await GetRaw($"reading_list/{id}/");
        var detail = JsonNode.Parse(body);
        if (detail?["previous"] is null && detail?["next"] is null)
        {
            continue;
        }

        await File.WriteAllTextAsync(Path.Combine(outDir, "reading-list-linked-detail.json"), body, ct);
        var info = await client.FindEventListAsync(name, ct);
        bool linked = info is not null && (info.PreviousName is not null || info.NextName is not null);
        Report("reading_list previous/next", linked, $"'{name}' has a link on Metron; parsed: {info?.ToString() ?? "nothing"}");
        return;
    }

    Report("reading_list previous/next", true, "none of the first 12 event lists has a previous/next link, so there is nothing to parse (not a failure)");
});

await Run("universe", async () =>
{
    var listing = await Dump("universe/", "universe-list.json");
    await Dump($"universe/?name={Uri.EscapeDataString(universeName)}", "universe-search.json");
    await Dump($"universe/?designation={Uri.EscapeDataString(universeName)}", "universe-search-designation.json");
    var sample = listing?["results"]?.AsArray().FirstOrDefault();
    int? sampleId = sample?["id"]?.GetValue<int>();
    string? sampleName = sample?["name"]?.GetValue<string>();
    if (sampleId is null || sampleName is null)
    {
        Report("universe", false, "Metron returned no universes at all");
        return;
    }

    await Dump($"universe/{sampleId}/", "universe-detail.json");
    var detail = await client.GetUniverseAsync(sampleId.Value, ct);
    var byName = await client.SearchUniversesAsync(sampleName, ct);
    var byDesignation = detail?.Designation is { } designation ? await client.SearchUniversesAsync(designation, ct) : Array.Empty<Paperbunkr.Data.Metadata.MetronUniverseInfo>();
    var series = await client.GetUniverseSeriesAsync(sampleId.Value, ct);
    var userTerm = await client.SearchUniversesAsync(universeName, ct);
    Report("universe", detail is not null && byName.Any(u => u.Id == sampleId) && (detail.Designation is null || byDesignation.Any(u => u.Id == sampleId)),
        $"sample {detail}; found by name: {byName.Any(u => u.Id == sampleId)}, by designation: {byDesignation.Any(u => u.Id == sampleId)}; " +
        $"{series.Count} series, first: {string.Join(", ", series.Take(3).Select(s => s.Name))}; '{universeName}' matches {userTerm.Count} universe(s)");
});

Console.WriteLine();
Console.WriteLine($"{(failures == 0 ? "All checks passed" : $"{failures} check(s) failed")}. Raw responses (no credentials): {outDir}");
return failures == 0 ? 0 : 2;
