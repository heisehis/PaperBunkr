using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services.Covers;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public class CoverThumbnailService
{
    private const int ThumbnailLongestEdge = 400;
    private const int JpegQuality = 85;

    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public CoverThumbnailService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal CoverThumbnailService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public bool TryGenerateThumbnail(int issueId, string filePath, long? fileSize = null, bool force = false)
    {
        bool ok = TryGenerateThumbnail(issueId, filePath, fileSize, force, out double? aspectRatio);
        if (ok && aspectRatio is double ratio)
        {
            CoverAspectRatioStore.ReportRatio(issueId, ratio);
        }

        return ok;
    }

    internal bool TryGenerateThumbnail(int issueId, string filePath, long? fileSize, bool force, out double? aspectRatio)
    {
        aspectRatio = null;
        string destPath = CoverThumbnailPaths.GetCachePath(issueId);

        if (!force)
        {
            if (!File.Exists(destPath))
            {
                CoverCacheAttic.TryRestoreById(issueId, CoverThumbnailPaths.ThumbnailDirectory, CoverThumbnailPaths.AtticDirectory);
            }

            if (File.Exists(destPath))
            {
                if (CoverImageDimensions.TryRead(destPath, out int w, out int h))
                {
                    aspectRatio = w / (double)h;
                }

                return true;
            }
        }

        int pageNumber = ResolveCoverPageNumber(issueId);
        using Bitmap? page = PageDecodeCore.DecodeSinglePage(filePath, pageNumber);
        if (page is null && pageNumber != 0)
        {
            using Bitmap? fallback = PageDecodeCore.DecodeSinglePage(filePath, 0);
            if (fallback is null)
            {
                return false;
            }

            return SaveThumbnail(issueId, fallback, out aspectRatio);
        }

        if (page is null)
        {
            return false;
        }

        return SaveThumbnail(issueId, page, out aspectRatio);
    }

    private static bool SaveThumbnail(int issueId, Bitmap page, out double? aspectRatio)
    {
        aspectRatio = null;

        try
        {
            var size = page.PixelSize;
            int longest = Math.Max(size.Width, size.Height);
            if (longest <= 0)
            {
                return false;
            }

            double scale = Math.Min(1.0, (double)ThumbnailLongestEdge / longest);
            var target = new PixelSize(
                Math.Max(1, (int)Math.Round(size.Width * scale)),
                Math.Max(1, (int)Math.Round(size.Height * scale)));

            using Bitmap scaled = page.CreateScaledBitmap(target, BitmapInterpolationMode.HighQuality);
            scaled.Save(CoverThumbnailPaths.GetCachePath(issueId), new JpegBitmapEncoderOptions { Quality = JpegQuality });
            aspectRatio = size.Width / (double)size.Height;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private int ResolveCoverPageNumber(int issueId)
    {
        try
        {
            using var context = _contextFactory();
            var issue = context.Issues.Find(issueId);
            if (issue is null)
            {
                return 0;
            }

            var coverPages = context.IssuePages
                .Where(page => page.IssueId == issueId && page.PageType == Paperbunkr.Data.Entities.PageType.Cover)
                .OrderBy(page => page.PageNumber)
                .Select(page => page.PageNumber)
                .ToList();
            return issue.PreferredCoverPageNumber is int preferred && coverPages.Contains(preferred)
                ? preferred
                : coverPages.FirstOrDefault();
        }
        catch
        {
            return 0;
        }
    }

    public bool TrySetIssueCoverPage(int issueId, string filePath, int pageNumber)
    {
        if (pageNumber < 0)
        {
            return false;
        }

        using Bitmap? page = PageDecodeCore.DecodeSinglePage(filePath, pageNumber);
        if (page is null || !SaveThumbnail(issueId, page, out var ratio) || ratio is null)
        {
            return false;
        }

        try
        {
            using var context = _contextFactory();
            var issue = context.Issues.Find(issueId);
            if (issue is null)
            {
                return false;
            }

            var row = context.IssuePages.FirstOrDefault(p => p.IssueId == issueId && p.PageNumber == pageNumber);
            if (row is null)
            {
                row = new Paperbunkr.Data.Entities.IssuePage { IssueId = issueId, PageNumber = pageNumber };
                context.IssuePages.Add(row);
            }

            row.PageType = Paperbunkr.Data.Entities.PageType.Cover;
            issue.PreferredCoverPageNumber = pageNumber;
            context.SaveChanges();
            CustomCoverPaths.Delete(issueId);
            CoverImageCache.InvalidateMemoryOnly(issueId.ToString(CultureInfo.InvariantCulture));
            CoverAspectRatioStore.ReportRatio(issueId, ratio.Value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool TrySetCustomCover(int issueId, string sourceImagePath)
    {
        try
        {
            using var source = new Bitmap(sourceImagePath);
            return TrySetCustomCoverCore(issueId, source);
        }
        catch
        {
            return false;
        }
    }

    public bool TrySetCustomCoverFromBytes(int issueId, byte[] imageBytes)
    {
        try
        {
            using var stream = new MemoryStream(imageBytes);
            using var source = new Bitmap(stream);
            return TrySetCustomCoverCore(issueId, source);
        }
        catch
        {
            return false;
        }
    }

    private static bool TrySetCustomCoverCore(int issueId, Bitmap source)
    {
        string destPath = CustomCoverPaths.GetCachePath(issueId);
        try
        {
            var size = source.PixelSize;
            int longest = Math.Max(size.Width, size.Height);
            if (longest <= 0)
            {
                return false;
            }

            double scale = Math.Min(1.0, (double)ThumbnailLongestEdge / longest);
            var target = new PixelSize(
                Math.Max(1, (int)Math.Round(size.Width * scale)),
                Math.Max(1, (int)Math.Round(size.Height * scale)));

            using Bitmap scaled = source.CreateScaledBitmap(target, BitmapInterpolationMode.HighQuality);
            scaled.Save(destPath, new JpegBitmapEncoderOptions { Quality = JpegQuality });

            TryDelete(CoverThumbnailPaths.GetCachePath(issueId));
            CoverImageCache.InvalidateMemoryOnly(issueId.ToString(CultureInfo.InvariantCulture));
            CoverAspectRatioStore.ReportRatio(issueId, size.Width / (double)size.Height);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string? GetEffectiveCoverPath(int issueId)
    {
        if (CustomCoverPaths.Exists(issueId))
        {
            return CustomCoverPaths.GetCachePath(issueId);
        }

        string generated = CoverThumbnailPaths.GetCachePath(issueId);
        if (File.Exists(generated))
        {
            return generated;
        }

        return Sharing.PeerCoverPaths.Exists(issueId) ? Sharing.PeerCoverPaths.GetCachePath(issueId) : null;
    }

    public void ResetCover(int issueId, string? filePath)
    {
        CoverImageCache.Invalidate(issueId);
        if (!string.IsNullOrEmpty(filePath))
        {
            TryGenerateThumbnail(issueId, filePath, FileSizeFor(issueId));
        }
    }

    public async Task GenerateAllAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        await Task.Run(
            () =>
            {
                using var context = _contextFactory();
                var all = context.Issues
                    .Where(i => i.FilePath != null)
                    .Select(i => new { i.Id, i.FilePath, i.FileSize })
                    .ToList();

                var validIds = new HashSet<int>(all.Select(i => i.Id));

                var candidates = all
                    .Where(i => !File.Exists(CoverThumbnailPaths.GetCachePath(i.Id))
                                && !CustomCoverPaths.Exists(i.Id))
                    .ToList();

                int total = candidates.Count;
                int done = 0;
                progress.Report((0, total));

                var learned = new List<(int IssueId, double Ratio)>();
                foreach (var candidate in candidates)
                {
                    ct.ThrowIfCancellationRequested();

                    try
                    {
                        if (TryGenerateThumbnail(candidate.Id, candidate.FilePath!, candidate.FileSize, force: false, out double? ratio) && ratio is double r)
                        {
                            learned.Add((candidate.Id, r));
                        }
                    }
                    catch
                    {
                    }

                    progress.Report((++done, total));
                }

                PersistAspectRatios(learned);
                BackfillAspectRatiosCore(ct);
                RunCacheMaintenance(validIds, all.Count);
            },
            ct);
    }

    private static void RunCacheMaintenance(HashSet<int> validIds, int issueCount)
    {
        try
        {
            CollectOrphans(validIds);
            CoverCacheAttic.Prune(CoverThumbnailPaths.AtticDirectory);
            CoverCacheState.RecordIssueCount(issueCount);
        }
        catch (Exception)
        {
        }
    }

    public Task BackfillAspectRatios(CancellationToken ct = default) =>
        Task.Run(() => BackfillAspectRatiosCore(ct), ct);

    private void BackfillAspectRatiosCore(CancellationToken ct)
    {
        using var context = _contextFactory();
        var pending = context.Issues
            .Where(i => i.CoverAspectRatio == null)
            .Select(i => new { i.Id, i.FilePath, i.FileSize })
            .ToList();

        var learned = new List<(int IssueId, double Ratio)>();
        foreach (var issue in pending)
        {
            ct.ThrowIfCancellationRequested();
            string path = CoverThumbnailPaths.GetCachePath(issue.Id);
            if (!File.Exists(path))
            {
                path = CustomCoverPaths.GetCachePath(issue.Id);
            }

            if (File.Exists(path) && CoverImageDimensions.TryRead(path, out int w, out int h) && w > 0 && h > 0)
            {
                learned.Add((issue.Id, w / (double)h));
            }
        }

        PersistAspectRatios(learned);
    }

    private void PersistAspectRatios(IReadOnlyCollection<(int IssueId, double Ratio)> learned)
    {
        if (learned.Count == 0)
        {
            return;
        }

        try
        {
            var byId = learned
                .Where(x => x.Ratio > 0 && !double.IsNaN(x.Ratio) && !double.IsInfinity(x.Ratio))
                .GroupBy(x => x.IssueId)
                .ToDictionary(g => g.Key, g => g.Last().Ratio);

            using var context = _contextFactory();
            var ids = byId.Keys.ToList();
            foreach (var row in context.Issues.Where(i => ids.Contains(i.Id)))
            {
                row.CoverAspectRatio = byId[row.Id];
            }

            context.SaveChanges();
            CoverAspectRatioStore.Prime(byId.Select(kv => (kv.Key, kv.Value)));
        }
        catch (Exception)
        {
        }
    }

    public async Task VerifyAllAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        await Task.Run(
            () =>
            {
                using var context = _contextFactory();
                var all = context.Issues
                    .Where(i => i.FilePath != null)
                    .Select(i => new { i.Id, i.FilePath, i.FileSize })
                    .ToList();

                var validIds = new HashSet<int>(all.Select(i => i.Id));

                int total = all.Count;
                int done = 0;
                progress.Report((0, total));

                foreach (var candidate in all)
                {
                    ct.ThrowIfCancellationRequested();

                    try
                    {
                        if (NeedsReverify(candidate.Id, candidate.FilePath!))
                        {
                            TryGenerateThumbnail(candidate.Id, candidate.FilePath!, candidate.FileSize, force: true);
                        }
                    }
                    catch
                    {
                    }

                    progress.Report((++done, total));
                }

                RunCacheMaintenance(validIds, all.Count);
            },
            ct);
    }

    public async Task RepairMissingAsync(IProgress<(int Done, int Total)> progress, CancellationToken ct = default)
    {
        await Task.Run(
            () =>
            {
                using var context = _contextFactory();
                var missing = context.Issues
                    .Where(i => i.FilePath != null)
                    .Select(i => new { i.Id, i.FilePath, i.FileSize })
                    .ToList()
                    .Where(i => !File.Exists(CoverThumbnailPaths.GetCachePath(i.Id))
                                && !CustomCoverPaths.Exists(i.Id)
                                && SourceReadable(i.FilePath!))
                    .ToList();

                int total = missing.Count;
                int done = 0;
                progress.Report((0, total));

                foreach (var issue in missing)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        TryGenerateThumbnail(issue.Id, issue.FilePath!, issue.FileSize, force: false);
                    }
                    catch
                    {
                    }

                    progress.Report((++done, total));
                }
            },
            ct);
    }

    private static bool NeedsReverify(int issueId, string sourcePath)
    {
        string cachePath = CoverThumbnailPaths.GetCachePath(issueId);
        if (!File.Exists(cachePath))
        {
            return true;
        }

        try
        {
            return File.GetLastWriteTimeUtc(sourcePath) > File.GetLastWriteTimeUtc(cachePath);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool SourceReadable(string path)
    {
        try
        {
            return File.Exists(path);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static void CollectOrphans(HashSet<int> validIds)
    {
        foreach (string path in CoverThumbnailPaths.EnumerateAll().ToList())
        {
            string stem = Path.GetFileNameWithoutExtension(path);
            if (!int.TryParse(stem, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || !validIds.Contains(id))
            {
                CoverCacheAttic.MoveToAttic(path, CoverThumbnailPaths.AtticDirectory);
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
    }

    private long? FileSizeFor(int issueId)
    {
        using var context = _contextFactory();
        return context.Issues.Where(i => i.Id == issueId).Select(i => i.FileSize).FirstOrDefault();
    }
}
