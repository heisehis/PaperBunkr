using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;
using Paperbunkr.Data;
using Paperbunkr.Data.Books;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public record BookFolderScanResult(int BooksAdded, int SeriesTouched, IReadOnlyList<int> AddedBookIds);

public class BookFolderScanService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public BookFolderScanService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal BookFolderScanService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<BookFolderScanResult> ScanAllAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(() => ScanAll(progress, ct), ct);
    }

    private BookFolderScanResult ScanAll(IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        using var context = _contextFactory();

        var existingPaths = new HashSet<string>(
            context.Books.Select(b => b.FilePath),
            StringComparer.OrdinalIgnoreCase);

        var candidateFiles = new List<(string Path, BookFormat Format)>();
        foreach (string folder in context.BookFolders.Select(f => f.Path).ToList())
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            candidateFiles.AddRange(
                Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                    .Where(f => !existingPaths.Contains(f))
                    .Select(f => (Path: f, Format: ClassifyFormat(f)))
                    .Where(c => c.Format is not null)
                    .Select(c => (c.Path, c.Format!.Value)));
        }

        return ImportFiles(context, candidateFiles, progress, ct);
    }

    public async Task<BookFolderScanResult> ImportNewFilesAsync(IReadOnlyCollection<string> files, IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        return await Task.Run(
            () =>
            {
                using var context = _contextFactory();

                var existingPaths = new HashSet<string>(
                    context.Books.Select(b => b.FilePath),
                    StringComparer.OrdinalIgnoreCase);

                var candidateFiles = files
                    .Where(f => !existingPaths.Contains(f))
                    .Select(f => (Path: f, Format: ClassifyFormat(f)))
                    .Where(c => c.Format is not null)
                    .Select(c => (c.Path, c.Format!.Value))
                    .ToList();

                return ImportFiles(context, candidateFiles, progress, ct);
            },
            ct).ConfigureAwait(false);
    }

    private static BookFormat? ClassifyFormat(string filePath)
    {
        if (filePath.EndsWith(".fb2.zip", StringComparison.OrdinalIgnoreCase))
        {
            return BookFormat.Fb2;
        }

        string extension = Path.GetExtension(filePath);
        if (string.Equals(extension, ".epub", StringComparison.OrdinalIgnoreCase))
        {
            return BookFormat.Epub;
        }

        if (string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return BookFormat.Pdf;
        }

        if (string.Equals(extension, ".fb2", StringComparison.OrdinalIgnoreCase))
        {
            return BookFormat.Fb2;
        }

        if (string.Equals(extension, ".mobi", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".azw3", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".azw", StringComparison.OrdinalIgnoreCase))
        {
            return BookFormat.Mobi;
        }

        return null;
    }

    private static BookFolderScanResult ImportFiles(PaperbunkrDbContext context, List<(string Path, BookFormat Format)> candidateFiles, IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        int total = candidateFiles.Count;
        int done = 0;
        progress.Report((0, total));

        var seriesByName = new Dictionary<string, BookSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in context.BookSeries.OrderBy(s => s.Id).ToList())
        {
            seriesByName.TryAdd(existing.Name, existing);
        }


        var seriesTouched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var addedBooks = new List<Book>();

        foreach (var (filePath, format) in candidateFiles)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                using IBookTextSource source = BookTextSourceFactory.Create(format, filePath);

                var book = new Book
                {
                    Title = source.Metadata.Title,
                    Author = source.Metadata.Author,
                    Format = format,
                    FilePath = filePath,
                    AddedTime = DateTime.UtcNow,
                };

                BookMetadataApplier.Apply(
                    book,
                    BookFieldValues.FromFile(source.Metadata),
                    BookFieldSourceKind.File,
                    sourceRef: null,
                    DateTime.UtcNow,
                    name =>
                    {
                        if (!seriesByName.TryGetValue(name, out var series))
                        {
                            series = new BookSeries { Name = name };
                            context.BookSeries.Add(series);
                            seriesByName[name] = series;
                        }

                        seriesTouched.Add(name);
                        return series;
                    });

                context.Books.Add(book);
                addedBooks.Add(book);
            }
            catch
            {
            }

            progress.Report((++done, total));
        }

        context.SaveChanges();
        return new BookFolderScanResult(addedBooks.Count, seriesTouched.Count, addedBooks.Select(b => b.Id).ToList());
    }
}
