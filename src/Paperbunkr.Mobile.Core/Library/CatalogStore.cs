using System.Globalization;
using System.Text.Json;

namespace Paperbunkr.Mobile.Core.Library;

public sealed record CatalogLoadProblem(string PreservedPath, string Reason);

public sealed record CatalogLoadResult(Catalog Catalog, CatalogLoadProblem? Problem);

public sealed class CatalogStore
{
    public const string FileName = "catalog.json";

    private readonly TimeProvider time;

    public CatalogStore(string filesDirectory, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(filesDirectory);
        DirectoryPath = filesDirectory;
        this.time = time ?? TimeProvider.System;
    }

    public string DirectoryPath { get; }

    public string FilePath => Path.Combine(DirectoryPath, FileName);

    private string TempPath => FilePath + ".tmp";

    internal Action<string>? BeforeCommit { get; set; }

    public CatalogLoadResult Load()
    {
        if (File.Exists(TempPath))
            File.Delete(TempPath);
        if (!File.Exists(FilePath))
            return new CatalogLoadResult(new Catalog(), null);

        var (catalog, reason) = Parse(FilePath);
        if (reason is null)
            return new CatalogLoadResult(catalog!, null);

        string preserved = Preserve();
        return new CatalogLoadResult(new Catalog(), new CatalogLoadProblem(preserved, reason));
    }

    public (Catalog? Catalog, string? Problem) Read()
    {
        if (!File.Exists(FilePath))
            return (null, null);
        try
        {
            return Parse(FilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, "The library file couldn't be read: " + ex.Message);
        }
    }

    private static (Catalog? Catalog, string? Problem) Parse(string path)
    {
        Catalog? catalog = null;
        string? reason = null;
        try
        {
            using var stream = File.OpenRead(path);
            catalog = JsonSerializer.Deserialize(stream, CatalogJsonContext.Default.Catalog);
            if (catalog is null)
                reason = "The library file is empty.";
            else if (catalog.Version > Catalog.CurrentVersion)
                reason = $"The library file was written by a newer version of Paperbunkr (schema {catalog.Version}).";
            else if (catalog.Entries is null || catalog.Entries.Any(e => e is null || e.Source is null || e.Fingerprint is null || e.Id == Guid.Empty))
                reason = "The library file is incomplete.";
        }
        catch (JsonException ex)
        {
            reason = "The library file is damaged: " + ex.Message;
        }
        return reason is null ? (catalog, null) : (null, reason);
    }

    public void Save(Catalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Directory.CreateDirectory(DirectoryPath);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(catalog, CatalogJsonContext.Default.Catalog);
        try
        {
            using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(json);
                fs.Flush(flushToDisk: true);
            }
            BeforeCommit?.Invoke(TempPath);
            File.Move(TempPath, FilePath, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(TempPath);
            }
            catch (IOException)
            {
            }
            throw;
        }
    }

    private string Preserve()
    {
        string stamp = time.GetUtcNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string target = Path.Combine(DirectoryPath, $"catalog.corrupt-{stamp}.json");
        for (int i = 1; File.Exists(target); i++)
            target = Path.Combine(DirectoryPath, $"catalog.corrupt-{stamp}-{i}.json");
        File.Move(FilePath, target);
        return target;
    }
}
