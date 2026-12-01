using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Paperbunkr.Data.Organizing;

public class OrganizerProfile
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string FolderTemplate { get; set; } = @"{<publisher>}\{<imprint>}\{<series>}{ (<startyear>{ <format>})}";

    public string FileTemplate { get; set; } = "{<series>}{ Vol.<volume>}{ #<number2>}{ (of <count2>)}{ ({<month>, }<year>)}";

    public OrganizerMode Mode { get; set; } = OrganizerMode.Move;

    public AutomationCollisionPolicy AutomationCollisionPolicy { get; set; } = AutomationCollisionPolicy.Rename;

    public bool RemoveEmptyFolders { get; set; } = true;

    public bool UseForScheduledRun { get; set; }

    public string BaseFolder { get; set; } = string.Empty;

    public bool UseFolder { get; set; } = true;

    public bool UseFileName { get; set; } = true;

    public string EmptyFolder { get; set; } = string.Empty;

    public string EmptyDataJson { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public Dictionary<string, string> EmptyData
    {
        get => DeserializeOrEmpty<Dictionary<string, string>>(EmptyDataJson) ?? new Dictionary<string, string>();
        set => EmptyDataJson = value is { Count: > 0 } ? JsonSerializer.Serialize(value) : string.Empty;
    }

    public bool FailEmptyValues { get; set; }

    public string FailedFieldsJson { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public List<string> FailedFields
    {
        get => DeserializeOrEmpty<List<string>>(FailedFieldsJson) ?? new List<string>();
        set => FailedFieldsJson = value is { Count: > 0 } ? JsonSerializer.Serialize(value) : string.Empty;
    }

    public string ExcludeFoldersJson { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public List<string> ExcludeFolders
    {
        get => DeserializeOrEmpty<List<string>>(ExcludeFoldersJson) ?? new List<string>();
        set => ExcludeFoldersJson = value is { Count: > 0 } ? JsonSerializer.Serialize(value) : string.Empty;
    }

    private static T? DeserializeOrEmpty<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    public string? ExcludeRuleJson { get; set; }

    public string MonthNamesJson { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public Dictionary<int, string> MonthNames
    {
        get
        {
            if (string.IsNullOrWhiteSpace(MonthNamesJson))
            {
                return new Dictionary<int, string>();
            }

            try
            {
                return JsonSerializer.Deserialize<Dictionary<int, string>>(MonthNamesJson) ?? new Dictionary<int, string>();
            }
            catch (JsonException)
            {
                return new Dictionary<int, string>();
            }
        }
        set => MonthNamesJson = value is { Count: > 0 } ? JsonSerializer.Serialize(value) : string.Empty;
    }
}

public class OrganizeBatch
{
    public int Id { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public string ProfileName { get; set; } = string.Empty;

    public string? BaseFolder { get; set; }

    public List<OrganizeMove> Moves { get; set; } = new();
}

public class OrganizeMove
{
    public int Id { get; set; }

    public int BatchId { get; set; }

    public OrganizeBatch? Batch { get; set; }

    public string OldPath { get; set; } = string.Empty;

    public string NewPath { get; set; } = string.Empty;

    public DateTime MovedAtUtc { get; set; }

    public bool IsReverted { get; set; }
}

public sealed class OrganizerProfileStore(Func<PaperbunkrDbContext> createContext)
{
    public IReadOnlyList<OrganizerProfile> GetAll()
    {
        using var context = createContext();
        return context.OrganizerProfiles.AsEnumerable().OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public OrganizerProfile? Get(int id)
    {
        using var context = createContext();
        return context.OrganizerProfiles.FirstOrDefault(p => p.Id == id);
    }

    public OrganizerProfile Save(OrganizerProfile profile)
    {
        using var context = createContext();
        if (profile.Id == 0)
        {
            context.OrganizerProfiles.Add(profile);
        }
        else
        {
            context.OrganizerProfiles.Update(profile);
        }

        context.SaveChanges();
        return profile;
    }

    public void Delete(int id)
    {
        using var context = createContext();
        var existing = context.OrganizerProfiles.FirstOrDefault(p => p.Id == id);
        if (existing is not null)
        {
            context.OrganizerProfiles.Remove(existing);
            context.SaveChanges();
        }
    }
}

public sealed class OrganizeUndoLog(Func<PaperbunkrDbContext> createContext)
{
    public int BeginBatch(string profileName, string? baseFolder = null)
    {
        using var context = createContext();
        var batch = new OrganizeBatch { StartedAtUtc = DateTime.UtcNow, ProfileName = profileName, BaseFolder = baseFolder };
        context.OrganizeBatches.Add(batch);
        context.SaveChanges();
        return batch.Id;
    }

    public void Record(int batchId, string oldPath, string newPath)
    {
        using var context = createContext();
        context.OrganizeMoves.Add(new OrganizeMove { BatchId = batchId, OldPath = oldPath, NewPath = newPath, MovedAtUtc = DateTime.UtcNow });
        context.SaveChanges();
    }

    public IReadOnlyList<OrganizeMove> GetLastBatch()
    {
        using var context = createContext();
        int? latestBatchId = context.OrganizeMoves.Max(m => (int?)m.BatchId);
        if (latestBatchId is null)
        {
            return Array.Empty<OrganizeMove>();
        }

        return context.OrganizeMoves.AsNoTracking().Where(m => m.BatchId == latestBatchId && !m.IsReverted).OrderByDescending(m => m.Id).ToList();
    }

    public string? GetBatchBaseFolder(int batchId)
    {
        using var context = createContext();
        return context.OrganizeBatches.AsNoTracking().Where(b => b.Id == batchId).Select(b => b.BaseFolder).FirstOrDefault();
    }

    public void MarkBatchReverted(int batchId)
    {
        using var context = createContext();
        foreach (var move in context.OrganizeMoves.Where(m => m.BatchId == batchId && !m.IsReverted).ToList())
        {
            move.IsReverted = true;
        }

        context.SaveChanges();
    }
}
