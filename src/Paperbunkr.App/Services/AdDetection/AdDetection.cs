using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.AdDetection;

public static class AdDetectionLimits
{
    public const int LeadingPages = 3;

    public const int TrailingPages = 10;

    public const int MatchDistance = 6;

    public const int DuplicateDistance = 2;

    public static IReadOnlyList<int> WindowFor(int pageCount)
    {
        var pages = new SortedSet<int>();
        for (int i = 0; i < Math.Min(LeadingPages, pageCount); i++)
        {
            pages.Add(i);
        }

        for (int i = Math.Max(0, pageCount - TrailingPages); i < pageCount; i++)
        {
            pages.Add(i);
        }

        return pages.ToList();
    }
}

public sealed record AdScanResult(int IssuesScanned, int PagesHashed, int ProposalsCreated, int IssuesFailed);

public interface IAdHashSeeder
{
    Task SeedAsync(int issueId, int pageNumber);

    Task UnseedAsync(int issueId, int pageNumber);
}

public sealed class AdPageDetectionService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public AdPageDetectionService(Func<PaperbunkrDbContext>? contextFactory = null)
    {
        _contextFactory = contextFactory ?? (() => PaperbunkrDb.CreateContext());
    }

    public async Task<AdScanResult> ScanAsync(IProgress<(int Done, int Total)>? progress, CancellationToken cancellationToken)
    {
        return await Task.Run(() => Scan(progress, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    internal AdScanResult Scan(IProgress<(int Done, int Total)>? progress, CancellationToken cancellationToken)
    {
        using var context = _contextFactory();

        var ads = context.AdPageHashes.AsNoTracking().OrderBy(a => a.Id).ToList();
        if (ads.Count == 0)
        {
            return new AdScanResult(0, 0, 0, 0);
        }

        var issues = context.Issues
            .Where(i => !i.IsPlaceholder && !i.FileIsMissing && i.FilePath != null)
            .Select(i => new { i.Id, i.FilePath })
            .ToList();

        int scanned = 0, hashed = 0, proposals = 0, failed = 0;
        progress?.Report((0, issues.Count));
        foreach (var issue in issues)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var (pagesHashed, created) = ScanIssue(context, issue.Id, issue.FilePath!, ads, cancellationToken);
                hashed += pagesHashed;
                proposals += created;
                scanned++;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                failed++;
                context.ChangeTracker.Clear();
            }

            progress?.Report((scanned + failed, issues.Count));
        }

        return new AdScanResult(scanned, hashed, proposals, failed);
    }

    private static (int PagesHashed, int ProposalsCreated) ScanIssue(
        PaperbunkrDbContext context, int issueId, string filePath, IReadOnlyList<AdPageHash> ads, CancellationToken cancellationToken)
    {
        string? stamp = ContentStampOf(filePath);
        if (stamp is null)
        {
            return (0, 0);
        }

        var taggedPages = context.IssuePages
            .Where(p => p.IssueId == issueId && p.PageType != PageType.Story)
            .Select(p => p.PageNumber)
            .ToHashSet();
        var proposedPages = context.AdPageProposals.Where(p => p.IssueId == issueId).Select(p => p.PageNumber).ToHashSet();
        var cached = context.PageHashes.Where(h => h.IssueId == issueId).ToDictionary(h => h.PageNumber);

        var provider = Paperbunkr.App.Services.PageDecodeCore.TryOpenProvider(filePath);
        if (provider is null)
        {
            throw new IOException($"Cannot open {filePath}");
        }

        int hashedNow = 0, created = 0;
        try
        {
            foreach (int page in AdDetectionLimits.WindowFor(provider.Count))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (taggedPages.Contains(page) || proposedPages.Contains(page))
                {
                    continue;
                }

                long hash;
                if (cached.TryGetValue(page, out var row) && row.ContentStamp == stamp)
                {
                    hash = row.Hash;
                }
                else
                {
                    long? computed = HashPage(provider, page);
                    if (computed is null)
                    {
                        continue;
                    }

                    hash = computed.Value;
                    hashedNow++;
                    if (row is null)
                    {
                        context.PageHashes.Add(new PageHash { IssueId = issueId, PageNumber = page, Hash = hash, ContentStamp = stamp });
                    }
                    else
                    {
                        row.Hash = hash;
                        row.ContentStamp = stamp;
                    }
                }

                var best = NearestAd(ads, hash);
                if (best is { Distance: <= AdDetectionLimits.MatchDistance } match)
                {
                    context.AdPageProposals.Add(new AdPageProposal
                    {
                        IssueId = issueId,
                        PageNumber = page,
                        MatchedAdHashId = match.Ad.Id,
                        Distance = match.Distance,
                        Status = AdPageProposalStatus.Pending,
                        CreatedAt = DateTime.UtcNow,
                    });
                    created++;
                }
            }
        }
        finally
        {
            provider.Dispose();
        }

        context.SaveChanges();
        return (hashedNow, created);
    }

    internal static (AdPageHash Ad, int Distance)? NearestAd(IReadOnlyList<AdPageHash> ads, long hash)
    {
        (AdPageHash Ad, int Distance)? best = null;
        foreach (var ad in ads)
        {
            int distance = PageHasher.Distance(ad.Hash, hash);
            if (best is null || distance < best.Value.Distance)
            {
                best = (ad, distance);
            }
        }

        return best;
    }

    internal static string? ContentStampOf(string filePath)
    {
        var info = new FileInfo(filePath);
        return info.Exists ? $"{info.Length}:{info.LastWriteTimeUtc.Ticks}" : null;
    }

    internal static long? HashPage(cYo.Projects.ComicRack.Engine.IO.Provider.ImageProvider provider, int page)
    {
        try
        {
            long? fromBytes = PageHasher.TryCompute(provider.GetByteImage(page));
            if (fromBytes is not null)
            {
                return fromBytes;
            }
        }
        catch
        {
        }

        try
        {
            using var bitmap = Paperbunkr.App.Services.PageDecodeCore.Decode(provider, page);
            return PageHasher.TryCompute(bitmap);
        }
        catch
        {
            return null;
        }
    }
}

public sealed class AdHashSeeder : IAdHashSeeder
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public AdHashSeeder(Func<PaperbunkrDbContext>? contextFactory = null)
    {
        _contextFactory = contextFactory ?? (() => PaperbunkrDb.CreateContext());
    }

    public Task SeedAsync(int issueId, int pageNumber) => Task.Run(() => Seed(issueId, pageNumber));

    public Task UnseedAsync(int issueId, int pageNumber) => Task.Run(() => Unseed(issueId, pageNumber));

    internal void Seed(int issueId, int pageNumber)
    {
        try
        {
            using var context = _contextFactory();
            string? path = context.Issues.Where(i => i.Id == issueId).Select(i => i.FilePath).FirstOrDefault();
            if (path is null)
            {
                return;
            }

            long? hash = HashFile(path, pageNumber);
            if (hash is null)
            {
                return;
            }

            var pending = context.AdPageProposals.FirstOrDefault(p => p.IssueId == issueId && p.PageNumber == pageNumber && p.Status == AdPageProposalStatus.Pending);
            if (pending is not null)
            {
                pending.Status = AdPageProposalStatus.Accepted;
                pending.ResolvedAt = DateTime.UtcNow;
            }

            bool known = context.AdPageHashes.AsEnumerable().Any(a => PageHasher.Distance(a.Hash, hash.Value) <= AdDetectionLimits.DuplicateDistance);
            if (!known)
            {
                context.AdPageHashes.Add(new AdPageHash { Hash = hash.Value, SourceIssueId = issueId, SourcePageNumber = pageNumber, CreatedAt = DateTime.UtcNow });
            }

            context.SaveChanges();
        }
        catch
        {
        }
    }

    internal void Unseed(int issueId, int pageNumber)
    {
        try
        {
            using var context = _contextFactory();
            var seeded = context.AdPageHashes.Where(a => a.SourceIssueId == issueId && a.SourcePageNumber == pageNumber).ToList();
            if (seeded.Count == 0)
            {
                return;
            }

            var ids = seeded.Select(a => a.Id).ToList();
            context.AdPageProposals.RemoveRange(context.AdPageProposals.Where(p => p.MatchedAdHashId != null && ids.Contains(p.MatchedAdHashId.Value) && p.Status == AdPageProposalStatus.Pending));
            context.AdPageHashes.RemoveRange(seeded);
            context.SaveChanges();
        }
        catch
        {
        }
    }

    private static long? HashFile(string filePath, int pageNumber)
    {
        var provider = Paperbunkr.App.Services.PageDecodeCore.TryOpenProvider(filePath);
        if (provider is null)
        {
            return null;
        }

        try
        {
            return pageNumber >= 0 && pageNumber < provider.Count ? AdPageDetectionService.HashPage(provider, pageNumber) : null;
        }
        finally
        {
            provider.Dispose();
        }
    }
}
