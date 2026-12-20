using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Reader;

public sealed record RecentReaderFile(
    string Path,
    long Size,
    int Page,
    ReadingMode? Direction,
    ImageFitMode? Fit,
    PageLayoutMode? Layout,
    DateTime ReadUtc);

public sealed class RecentReaderFiles
{
    public const int Capacity = 100;

    private readonly string _file;

    public RecentReaderFiles(string? file = null) => _file = file ?? AppDataPaths.Combine("reader-recent.json");

    public RecentReaderFile? Find(string path, long size) =>
        Load().FirstOrDefault(e => Same(e.Path, path) && e.Size == size);

    public void Save(RecentReaderFile entry)
    {
        var entries = Load().Where(e => !Same(e.Path, entry.Path)).Prepend(entry).Take(Capacity).ToList();
        Write(entries);
    }

    public void Remove(string path) => Write(Load().Where(e => !Same(e.Path, path)).ToList());

    public IReadOnlyList<RecentReaderFile> Load()
    {
        try
        {
            if (!File.Exists(_file))
            {
                return Array.Empty<RecentReaderFile>();
            }

            var entries = JsonSerializer.Deserialize<List<RecentReaderFile>>(File.ReadAllText(_file));
            return entries?.Where(e => e is not null && !string.IsNullOrWhiteSpace(e.Path)).ToList()
                ?? (IReadOnlyList<RecentReaderFile>)Array.Empty<RecentReaderFile>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return Array.Empty<RecentReaderFile>();
        }
    }

    private void Write(IReadOnlyList<RecentReaderFile> entries)
    {
        try
        {
            string? folder = Path.GetDirectoryName(_file);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string temp = _file + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(entries));
            File.Move(temp, _file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DiagnosticsService.LogMilestone($"Recent reader files not saved: {ex.Message}");
        }
    }

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
