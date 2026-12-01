using Microsoft.Data.Sqlite;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Core.Data;

public enum CatalogImportOutcome
{
    NothingToImport,
    Imported,
    AlreadyImported,
    Failed,
}

public sealed record CatalogImportResult(CatalogImportOutcome Outcome, int ImportedCount = 0, string? Message = null);

public sealed class CatalogJsonImporter(Database database)
{
    public const string ImportedFileName = "catalog.v1.imported.json";

    internal Action<int>? AfterEntrySaved { get; set; }

    public CatalogImportResult ImportIfNeeded(string filesDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filesDirectory);
        var store = new CatalogStore(filesDirectory);
        string sourcePath = store.FilePath;
        string importedPath = Path.Combine(filesDirectory, ImportedFileName);
        var settings = new SettingsRepository(database);

        if (settings.Get(SettingKeys.CatalogV1Imported) == "true")
            return File.Exists(sourcePath)
                ? FinishRename(sourcePath, importedPath, CatalogImportOutcome.AlreadyImported, 0)
                : new CatalogImportResult(CatalogImportOutcome.NothingToImport);
        if (!File.Exists(sourcePath))
            return new CatalogImportResult(CatalogImportOutcome.NothingToImport);

        var (catalog, problem) = store.Read();
        if (catalog is null)
            return new CatalogImportResult(CatalogImportOutcome.Failed,
                Message: $"Paperbunkr couldn't move your library to the new format. {problem} The file was kept; it will try again next time.");

        lock (database.SyncRoot)
        {
            var comics = new ComicRepository(database);
            if (comics.Count() != 0)
                return new CatalogImportResult(CatalogImportOutcome.Failed,
                    Message: "Paperbunkr couldn't move your library to the new format: the new library already has comics in it. The old file was kept.");
            try
            {
                using var transaction = database.Connection.BeginTransaction();
                for (int i = 0; i < catalog.Entries.Count; i++)
                {
                    comics.Save(catalog.Entries[i], transaction);
                    AfterEntrySaved?.Invoke(i);
                }
                if (catalog.LastUsedDirection is { } direction)
                    settings.Set(SettingKeys.LastUsedDirection, direction.ToString(), transaction);
                if (catalog.Entries.Count != 0)
                    settings.Set(SettingKeys.HasEverAdded, "true", transaction);
                settings.Set(SettingKeys.CatalogV1Imported, "true", transaction);
                transaction.Commit();
            }
            catch (Exception ex) when (ex is SqliteException or IOException or InvalidOperationException)
            {
                return new CatalogImportResult(CatalogImportOutcome.Failed,
                    Message: $"Paperbunkr couldn't move your library to the new format ({ex.Message}). The file was kept; it will try again next time.");
            }
        }

        return FinishRename(sourcePath, importedPath, CatalogImportOutcome.Imported, catalog.Entries.Count);
    }

    private static CatalogImportResult FinishRename(string sourcePath, string importedPath, CatalogImportOutcome outcome, int count)
    {
        try
        {
            string target = importedPath;
            for (int i = 1; File.Exists(target); i++)
                target = Path.Combine(Path.GetDirectoryName(importedPath)!, $"catalog.v1.imported-{i}.json");
            File.Move(sourcePath, target);
            return new CatalogImportResult(outcome, count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new CatalogImportResult(outcome, count);
        }
    }
}
