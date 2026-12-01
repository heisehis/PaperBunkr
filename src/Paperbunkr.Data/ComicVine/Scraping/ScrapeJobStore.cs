using System.Text.Json;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed class ScrapeJobRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Kind { get; set; } = "Selection";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public bool Interactive { get; set; }

    public List<int> Pending { get; set; } = new();

    public int Done { get; set; }

    public int Total { get; set; }
}

public sealed class ScrapeJobStore(string folder)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public static ScrapeJobStore? Shared { get; set; }

    public const int MinimumBooks = 10;

    public void Save(ScrapeJobRecord job)
    {
        try
        {
            Directory.CreateDirectory(folder);
            string path = PathFor(job.Id);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(job, Json));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Delete(Guid id)
    {
        try
        {
            File.Delete(PathFor(id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public IReadOnlyList<ScrapeJobRecord> LoadUnfinished()
    {
        if (!Directory.Exists(folder))
        {
            return Array.Empty<ScrapeJobRecord>();
        }

        var jobs = new List<ScrapeJobRecord>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                var job = JsonSerializer.Deserialize<ScrapeJobRecord>(File.ReadAllText(file), Json);
                if (job is { Pending.Count: > 0 })
                {
                    jobs.Add(job);
                }
                else
                {
                    File.Delete(file);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
            }
        }

        return jobs.OrderByDescending(j => j.CreatedUtc).ToList();
    }

    private string PathFor(Guid id) => Path.Combine(folder, id.ToString("N") + ".json");
}
