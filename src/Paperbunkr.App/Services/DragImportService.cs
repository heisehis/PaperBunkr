using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using Paperbunkr.App.Scraper.Import;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Organizing;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.Services;

public record DragImportResult(
    int Imported,
    int AlreadyInLibrary,
    int SkippedUnsupported,
    int ReadingListsImported,
    IReadOnlyList<int> IssueIds,
    int SmartListsImported = 0,
    IReadOnlyList<string>? ImportNotes = null,
    int ProfilesImported = 0,
    PreparedImport? PendingReadingLists = null);

public class DragImportService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly LibraryFolderScanner _scanner;
    private readonly bool _previewReadingLists;

    public DragImportService(bool previewReadingLists = false)
        : this(PaperbunkrDb.CreateContext, new LibraryFolderScanner())
    {
        _previewReadingLists = previewReadingLists;
    }

    internal DragImportService(Func<PaperbunkrDbContext> contextFactory, LibraryFolderScanner scanner, bool previewReadingLists = false)
    {
        _contextFactory = contextFactory;
        _scanner = scanner;
        _previewReadingLists = previewReadingLists;
    }

    public Task<DragImportResult> ImportAsync(IReadOnlyList<string> paths, CancellationToken ct = default)
    {
        return Task.Run(() => Import(paths, ct), ct);
    }

    private DragImportResult Import(IReadOnlyList<string> paths, CancellationToken ct)
    {
        var supportedExtensions = new HashSet<string>(Providers.Readers.GetFileExtensions(), StringComparer.OrdinalIgnoreCase);

        var comicFiles = new List<string>();
        var readingListFiles = new List<string>();
        int skippedUnsupported = 0;

        using (var context = _contextFactory())
        {
            var registered = new HashSet<string>(context.WatchedFolders.Select(w => w.Path), StringComparer.OrdinalIgnoreCase);
            bool addedFolder = false;

            foreach (string path in paths)
            {
                ct.ThrowIfCancellationRequested();

                if (Directory.Exists(path))
                {
                    if (registered.Add(path))
                    {
                        context.WatchedFolders.Add(new WatchedFolder { Path = path });
                        addedFolder = true;
                    }

                    comicFiles.AddRange(EnumerateComicFiles(path, supportedExtensions));
                }
                else if (File.Exists(path))
                {
                    string ext = Path.GetExtension(path);
                    if (ext.Equals(".cbl", StringComparison.OrdinalIgnoreCase) || ext.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                        || ext.Equals(".lop", StringComparison.OrdinalIgnoreCase))
                    {
                        readingListFiles.Add(path);
                    }
                    else if (supportedExtensions.Contains(ext))
                    {
                        comicFiles.Add(path);
                    }
                    else
                    {
                        skippedUnsupported++;
                    }
                }
            }

            if (addedFolder)
            {
                context.SaveChanges();
            }
        }

        int imported = 0;
        if (comicFiles.Count > 0)
        {
            imported = _scanner.ImportNewFilesAsync(comicFiles, new Progress<(int Done, int Total)>(), ct)
                .GetAwaiter().GetResult().IssuesAdded;
        }

        int readingListsImported = 0;
        int smartListsImported = 0;
        int profilesImported = 0;
        var importNotes = new List<string>();
        var preparedLists = new List<PreparedReadingList>();
        foreach (string file in readingListFiles)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                if (Path.GetExtension(file).Equals(".lop", StringComparison.OrdinalIgnoreCase))
                {
                    var summary = LopProfileImporter.Import(new OrganizerProfileStore(_contextFactory), file);
                    profilesImported += summary.Saved.Count;
                    importNotes.AddRange(summary.Notes);
                    continue;
                }

                using var context = _contextFactory();
                if (_previewReadingLists && (!Path.GetExtension(file).Equals(".cbl", StringComparison.OrdinalIgnoreCase)
                    || CblFile.Detect(file) == CblFileKind.ReadingList))
                {
                    preparedLists.Add(Path.GetExtension(file).Equals(".csv", StringComparison.OrdinalIgnoreCase)
                        ? CsvReadingListIO.Prepare(file) : CblReadingListIO.Prepare(file));
                    continue;
                }
                if (Path.GetExtension(file).Equals(".cbl", StringComparison.OrdinalIgnoreCase))
                {
                    CblImportResult cbl = CblImport.ImportAny(context, file);
                    importNotes.AddRange(cbl.Warnings.Select(w => w.ToString()));
                    if (cbl.Refused)
                    {
                        importNotes.Add(cbl.RefusedReason!);
                    }
                    else if (cbl.Kind == CblFileKind.SmartList)
                    {
                        smartListsImported++;
                    }
                    else
                    {
                        readingListsImported++;
                    }

                    continue;
                }

                CsvReadingListIO.Import(context, file);
                readingListsImported++;
            }
            catch (Exception ex)
            {
                importNotes.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }
        }

        IReadOnlyList<int> issueIds = Array.Empty<int>();
        if (comicFiles.Count > 0)
        {
            var wanted = new HashSet<string>(comicFiles, StringComparer.OrdinalIgnoreCase);
            using var context = _contextFactory();
            issueIds = context.Issues
                .Where(i => i.FilePath != null)
                .Select(i => new { i.Id, i.FilePath })
                .AsEnumerable()
                .Where(x => wanted.Contains(x.FilePath!))
                .Select(x => x.Id)
                .ToList();
        }

        int alreadyInLibrary = Math.Max(0, issueIds.Count - imported);

        return new DragImportResult(imported, alreadyInLibrary, skippedUnsupported, readingListsImported, issueIds, smartListsImported, importNotes, profilesImported,
            preparedLists.Count == 0 ? null : new PreparedImport(preparedLists, importNotes));
    }

    private static IEnumerable<string> EnumerateComicFiles(string folder, HashSet<string> supportedExtensions)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(f => supportedExtensions.Contains(Path.GetExtension(f)))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }
}
