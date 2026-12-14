using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public interface IHomePickSkipStore
{
    IReadOnlySet<int> SkippedSeriesIds(DateOnly day);

    void Skip(int seriesId, DateOnly day);

    void Restore(int seriesId, DateOnly day);
}

public sealed class MemoryHomePickSkipStore : IHomePickSkipStore
{
    private readonly Dictionary<DateOnly, HashSet<int>> _days = new();

    public IReadOnlySet<int> SkippedSeriesIds(DateOnly day) =>
        _days.TryGetValue(day, out var ids) ? new HashSet<int>(ids) : new HashSet<int>();

    public void Skip(int seriesId, DateOnly day)
    {
        if (!_days.TryGetValue(day, out var ids))
        {
            _days[day] = ids = new HashSet<int>();
        }

        ids.Add(seriesId);
    }

    public void Restore(int seriesId, DateOnly day)
    {
        if (_days.TryGetValue(day, out var ids))
        {
            ids.Remove(seriesId);
        }
    }
}

public sealed class HomePickSkipStore : IHomePickSkipStore
{
    public const string FileName = "home-picks.json";

    private readonly string? _folder;

    public HomePickSkipStore(string? folder = null) => _folder = folder;

    private string Path_ => System.IO.Path.Combine(
        _folder ?? System.IO.Path.GetDirectoryName(PaperbunkrDbContext.DatabasePathOverride ?? PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".",
        FileName);

    private sealed class Document
    {
        public string Date { get; set; } = string.Empty;

        public List<int> SeriesIds { get; set; } = new();
    }

    public IReadOnlySet<int> SkippedSeriesIds(DateOnly day) => Load(day).SeriesIds.ToHashSet();

    public void Skip(int seriesId, DateOnly day)
    {
        var doc = Load(day);
        if (!doc.SeriesIds.Contains(seriesId))
        {
            doc.SeriesIds.Add(seriesId);
            Save(doc);
        }
    }

    public void Restore(int seriesId, DateOnly day)
    {
        var doc = Load(day);
        if (doc.SeriesIds.Remove(seriesId))
        {
            Save(doc);
        }
    }

    private Document Load(DateOnly day)
    {
        string stamp = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        try
        {
            if (File.Exists(Path_) && JsonSerializer.Deserialize<Document>(File.ReadAllText(Path_)) is { } doc && doc.Date == stamp)
            {
                return doc;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            DiagnosticsService.LogMilestone($"Home picks file not read ({ex.Message}).");
        }

        return new Document { Date = stamp };
    }

    private void Save(Document doc)
    {
        try
        {
            File.WriteAllText(Path_, JsonSerializer.Serialize(doc));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DiagnosticsService.LogMilestone($"Home picks file not written ({ex.Message}).");
        }
    }
}
