using System;
using System.IO;
using System.Text.Json;

namespace Paperbunkr.App.Services.Covers;

public sealed record CoverCacheState
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; }

    public string Generation { get; init; } = string.Empty;

    public int IssueCount { get; init; }

    public int BookCount { get; init; }

    public bool RebuildPending { get; init; }

    public static CoverCacheState Default => new();

    public static string FilePath { get; set; } = BuildDefaultPath();

    private static string BuildDefaultPath()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("cover-cache-state.json");
    }

    public static CoverCacheState Read()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return Default;
            }

            string json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<CoverCacheState>(json) ?? Default;
        }
        catch (Exception)
        {
            return Default;
        }
    }

    public void Write()
    {
        try
        {
            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
        }
    }

    public static void RecordCounts(int issueCount, int bookCount) =>
        WithSchema(s => s with { IssueCount = issueCount, BookCount = bookCount });

    public static void RecordIssueCount(int issueCount) => WithSchema(s => s with { IssueCount = issueCount });

    public static void RecordBookCount(int bookCount) => WithSchema(s => s with { BookCount = bookCount });

    private static void WithSchema(Func<CoverCacheState, CoverCacheState> mutate)
    {
        var current = Read();
        var next = mutate(current) with
        {
            SchemaVersion = CurrentSchemaVersion,
            Generation = string.IsNullOrEmpty(current.Generation) ? Guid.NewGuid().ToString("N") : current.Generation,
        };
        next.Write();
    }

    public static void NewGeneration()
    {
        var current = Read();
        (current with
        {
            SchemaVersion = CurrentSchemaVersion,
            Generation = Guid.NewGuid().ToString("N"),
            RebuildPending = false,
        }).Write();
    }

    public static void MarkRebuildPending()
    {
        (Read() with { RebuildPending = true }).Write();
    }

    public static bool LooksLikeUnannouncedRebuild(int currentIssueCount, int currentBookCount)
    {
        var s = Read();
        if (s.IssueCount == 0 && s.BookCount == 0)
        {
            return false;
        }

        bool issuesCollapsed = s.IssueCount > 0 && currentIssueCount * 2 < s.IssueCount;
        bool booksCollapsed = s.BookCount > 0 && currentBookCount * 2 < s.BookCount;
        return issuesCollapsed || booksCollapsed;
    }
}
