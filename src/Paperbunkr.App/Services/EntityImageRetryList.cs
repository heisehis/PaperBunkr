using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed class EntityImageRetryList
{
    public static readonly TimeSpan RestFor = TimeSpan.FromDays(1);

    private readonly Dictionary<(ComicMetadataEntityKind Kind, int Id), DateTime> _failedAt = new();

    public static string DefaultPath => AppDataPaths.Combine("entity-image-retry.txt");

    public bool HasFailed(ComicMetadataEntityKind kind, int id) => _failedAt.ContainsKey((kind, id));

    public bool IsResting(ComicMetadataEntityKind kind, int id, DateTime utcNow) =>
        _failedAt.TryGetValue((kind, id), out var at) && utcNow - at < RestFor;

    public void Record(ComicMetadataEntityKind kind, int id, DateTime utcNow) => _failedAt[(kind, id)] = utcNow;

    public void Forget(ComicMetadataEntityKind kind, int id) => _failedAt.Remove((kind, id));

    public static EntityImageRetryList Load(string? path)
    {
        var list = new EntityImageRetryList();
        if (path is null)
        {
            return list;
        }

        try
        {
            if (!File.Exists(path))
            {
                return list;
            }

            foreach (string line in File.ReadAllLines(path))
            {
                string[] parts = line.Split('|');
                if (parts.Length == 3
                    && Enum.TryParse<ComicMetadataEntityKind>(parts[0], out var kind)
                    && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                    && DateTime.TryParse(parts[2], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at))
                {
                    list._failedAt[(kind, id)] = at;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return list;
    }

    public void Save(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            File.WriteAllLines(path, _failedAt.Select(e => string.Join('|',
                e.Key.Kind.ToString(), e.Key.Id.ToString(CultureInfo.InvariantCulture), e.Value.ToString("O", CultureInfo.InvariantCulture))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
