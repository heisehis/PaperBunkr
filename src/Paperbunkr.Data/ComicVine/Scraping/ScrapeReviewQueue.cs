using System.Text.Json;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed record ScrapeReviewItem(int IssueId, string BookLabel, string? Reason, DateTime AddedUtc);

public sealed class ScrapeReviewQueue(string path)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private readonly object _gate = new();

    public static ScrapeReviewQueue? Shared { get; set; }

    public event EventHandler? Changed;

    public IReadOnlyList<ScrapeReviewItem> Load()
    {
        lock (_gate)
        {
            return Read();
        }
    }

    public void Add(IEnumerable<ScrapeReviewItem> items)
    {
        lock (_gate)
        {
            var byId = Read().ToDictionary(i => i.IssueId);
            foreach (var item in items)
            {
                byId[item.IssueId] = item;
            }

            Write(byId.Values.OrderBy(i => i.AddedUtc).ToList());
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(IEnumerable<int> issueIds)
    {
        var ids = issueIds.ToHashSet();
        lock (_gate)
        {
            Write(Read().Where(i => !ids.Contains(i.IssueId)).ToList());
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private List<ScrapeReviewItem> Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<List<ScrapeReviewItem>>(File.ReadAllText(path), Json) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    private void Write(List<ScrapeReviewItem> items)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(items, Json));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
