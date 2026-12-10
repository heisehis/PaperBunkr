using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Books;
using Paperbunkr.Data.Calibre;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.Opds;

public sealed class OpdsDownloadService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly OpdsClient _client;
    private readonly Func<string, Task<int?>> _importFile;
    private readonly Func<string, Task<int?>> _importComic;

    public OpdsDownloadService(Func<PaperbunkrDbContext>? contextFactory = null, OpdsClient? client = null, Func<string, Task<int?>>? importFile = null, Func<string, Task<int?>>? importComic = null)
    {
        _contextFactory = contextFactory ?? PaperbunkrDb.CreateContext;
        _client = client ?? new OpdsClient();
        _importFile = importFile ?? ImportWithScanner;
        _importComic = importComic ?? ImportComicWithScanner;
    }

    private static async Task<int?> ImportComicWithScanner(string path)
    {
        var result = await new LibraryFolderScanner { TrustEmbeddedSeries = true }.ImportNewFilesAsync([path], new Progress<(int Done, int Total)>()).ConfigureAwait(false);
        if (result.AddedIssueIds.Count > 0)
        {
            return result.AddedIssueIds[0];
        }

        using var context = PaperbunkrDb.CreateContext();
        return context.Issues.Where(i => i.FilePath == path).Select(i => (int?)i.Id).FirstOrDefault();
    }

    private static async Task<int?> ImportWithScanner(string path)
    {
        var result = await new BookFolderScanService().ImportNewFilesAsync([path], new Progress<(int Done, int Total)>()).ConfigureAwait(false);
        if (result.AddedBookIds.Count > 0)
        {
            return result.AddedBookIds[0];
        }

        using var context = PaperbunkrDb.CreateContext();
        return context.Books.Where(b => b.FilePath == path).Select(b => (int?)b.Id).FirstOrDefault();
    }

    public async Task<(string Path, int? BookId)> DownloadAsync(OpdsCatalog catalog, OpdsEntry entry, string folder, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var link = OpdsClient.ChooseAcquisition(entry.Acquisitions)
            ?? throw new InvalidDataException("This entry offers no EPUB, FB2, MOBI or PDF.");
        return await DownloadAsync(catalog, entry, link, folder, progress, ct).ConfigureAwait(false);
    }

    public async Task<(string Path, int? BookId)> DownloadAsync(OpdsCatalog catalog, OpdsEntry entry, OpdsLink link, string folder, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var credentials = OpdsCatalogStore.CredentialsOf(catalog);
        string name = string.IsNullOrWhiteSpace(entry.Author) ? entry.Title : $"{entry.Title} - {entry.Author}";
        string path = await _client.DownloadAsync(link, folder, name, credentials, progress, ct).ConfigureAwait(false);
        var (bookId, _) = await ImportAndRecordAsync(catalog.Id, entry, path, OpdsTarget.Books).ConfigureAwait(false);
        return (path, bookId);
    }

    public static bool IsInLibrary(PaperbunkrDbContext context, int catalogId, string entryId)
    {
        var records = context.OpdsDownloads.Where(d => d.CatalogId == catalogId && d.EntryId == entryId).ToList();
        return records.Any(d => (d.BookId is int book && context.Books.Any(b => b.Id == book))
            || (d.IssueId is int issue && context.Issues.Any(i => i.Id == issue)));
    }

    public async Task<(int? BookId, int? IssueId)> ImportAndRecordAsync(int catalogId, OpdsEntry entry, string path, OpdsTarget target, bool requireImport = false)
    {
        bool comic = target == OpdsTarget.Comics && Path.GetExtension(path).ToLowerInvariant() is ".cbz" or ".cbr" or ".cb7" or ".pdf";
        if (requireImport)
        {
            ForgetRemoval(path);
        }

        int? bookId = comic ? null : await _importFile(path).ConfigureAwait(false);
        int? issueId = comic ? await _importComic(path).ConfigureAwait(false) : null;
        if (requireImport && bookId is null && issueId is null)
        {
            throw new InvalidDataException("The library could not read this file.");
        }

        using var context = _contextFactory();
        context.OpdsDownloads.Add(new OpdsDownload
        {
            CatalogId = catalogId,
            EntryId = entry.Id,
            Title = entry.Title,
            Author = entry.Author,
            FilePath = path,
            DownloadedUtc = DateTime.UtcNow,
            BookId = bookId,
            IssueId = issueId,
        });

        if (bookId is int id)
        {
            ApplyMetadata(context, id, entry);
        }

        if (issueId is int issue)
        {
            ApplyComicMetadata(context, issue, entry);
            CarryStreamProgress(context, catalogId, entry.Id, issue);
        }

        context.SaveChanges();
        return (bookId, issueId);
    }

    private void ForgetRemoval(string path)
    {
        using var context = _contextFactory();
        var removed = context.RemovedFilePaths.Where(r => r.FilePath == path).ToList();
        if (removed.Count > 0)
        {
            context.RemovedFilePaths.RemoveRange(removed);
            context.SaveChanges();
        }
    }

    public static string ComicFolderFor(PaperbunkrDbContext context, OpdsEntry entry)
    {
        string root = context.GetOrCreateAppSettings().OpdsComicDownloadFolder is { Length: > 0 } saved
            ? saved
            : context.WatchedFolders.OrderBy(f => f.Id).Select(f => f.Path).FirstOrDefault() is { Length: > 0 } watched
                ? Path.Combine(watched, "Paperbunkr Downloads")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Paperbunkr Downloads");
        return string.IsNullOrWhiteSpace(entry.Series) ? root : Path.Combine(root, OpdsClient.SanitizeFileName(entry.Series));
    }

    public static string BookFolderFor(PaperbunkrDbContext context) =>
        context.GetOrCreateAppSettings().OpdsDownloadFolder is { Length: > 0 } saved
            ? saved
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Paperbunkr Downloads", "Books");

    private static void ApplyComicMetadata(PaperbunkrDbContext context, int issueId, OpdsEntry entry)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(issue.Title) && !string.IsNullOrWhiteSpace(entry.Title)) issue.Title = entry.Title;
        if (string.IsNullOrWhiteSpace(issue.Number) && entry.SeriesIndex is float index) issue.Number = index.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(issue.Writer) && entry.Author is { } author) issue.Writer = author;
        if (string.IsNullOrWhiteSpace(issue.Summary) && entry.Summary is { } summary) issue.Summary = summary;
        if (string.IsNullOrWhiteSpace(issue.LanguageISO) && CalibreMapper.MapLanguage(entry.Language) is { } language) issue.LanguageISO = language;
        if (issue.Year is null && entry.Published is DateTime published)
        {
            issue.Year = published.Year;
            issue.Month ??= published.Month;
            issue.Day ??= published.Day;
        }
    }

    private static void CarryStreamProgress(PaperbunkrDbContext context, int catalogId, string entryId, int issueId)
    {
        var progress = context.OpdsStreamProgresses.FirstOrDefault(p => p.CatalogId == catalogId && p.EntryId == entryId);
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (progress is null || issue is null || progress.LastPage <= 0)
        {
            return;
        }

        if (issue.LastPageRead is null || issue.LastPageRead < progress.LastPage)
        {
            issue.LastPageRead = progress.LastPage;
            issue.OpenedTime ??= progress.UpdatedUtc;
        }
    }

    private static void ApplyMetadata(PaperbunkrDbContext context, int bookId, OpdsEntry entry)
    {
        var book = context.Books.Include(b => b.Tags).Include(b => b.FieldSources).Include(b => b.BookSeries).FirstOrDefault(b => b.Id == bookId);
        if (book is null)
        {
            return;
        }

        var seriesByName = context.BookSeries.OrderBy(s => s.Id).ToList().GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        BookMetadataApplier.Apply(
            book,
            new BookFieldValues
            {
                Summary = entry.Summary,
                SeriesName = entry.Series,
                SeriesIndex = entry.SeriesIndex,
                LanguageISO = CalibreMapper.MapLanguage(entry.Language),
                Tags = entry.Categories,
            },
            BookFieldSourceKind.Opds,
            entry.Id,
            DateTime.UtcNow,
            seriesName =>
            {
                if (!seriesByName.TryGetValue(seriesName, out var series))
                {
                    series = new BookSeries { Name = seriesName };
                    context.BookSeries.Add(series);
                    seriesByName[seriesName] = series;
                }

                return series;
            });
    }

    public HashSet<string> InLibrary(int catalogId, IEnumerable<OpdsEntry> entries)
    {
        using var context = _contextFactory();
        var existingBookIds = context.Books.Select(b => b.Id).ToHashSet();
        var downloaded = context.OpdsDownloads.Where(d => d.CatalogId == catalogId && d.BookId != null).ToList()
            .Where(d => existingBookIds.Contains(d.BookId!.Value)).Select(d => d.EntryId).ToHashSet();
        var existingIssueIds = context.Issues.Select(i => i.Id).ToHashSet();
        downloaded.UnionWith(context.OpdsDownloads.Where(d => d.CatalogId == catalogId && d.IssueId != null).ToList()
            .Where(d => existingIssueIds.Contains(d.IssueId!.Value)).Select(d => d.EntryId));
        var keys = context.Books.Select(b => new { b.Title, b.Author }).ToList()
            .Select(b => Key(b.Title, b.Author)).ToHashSet();

        return entries.Where(e => downloaded.Contains(e.Id) || keys.Contains(Key(e.Title, e.Author))).Select(e => e.Id).ToHashSet();
    }

    private static string Key(string? title, string? author) =>
        CalibreMapper.NormalizeForMatch(title) + "|" + CalibreMapper.NormalizeForMatch(author);
}
