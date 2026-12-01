using System;
using System.Collections.Generic;
using Paperbunkr.App.Services.AdDetection;

namespace Paperbunkr.App.Services.Compare;

public readonly record struct PageMatch(int PageB, int? Distance)
{
    public bool IsMatched => Distance is not null;
}

public static class PageAligner
{
    public const int Window = 8;

    public const int MaxDistance = 12;

    public static int Expected(int pageA, int offset, int pageCountB) => Math.Clamp(pageA + offset, 0, Math.Max(0, pageCountB - 1));

    public static PageMatch FindMatch(long hashA, int pageA, int offset, int pageCountB, Func<int, long?> hashB, int window = Window, int maxDistance = MaxDistance)
    {
        int expected = Expected(pageA, offset, pageCountB);
        int best = -1;
        int bestDistance = int.MaxValue;
        int from = Math.Max(0, expected - window);
        int to = Math.Min(pageCountB - 1, expected + window);
        for (int page = from; page <= to; page++)
        {
            if (hashB(page) is not { } other)
            {
                continue;
            }

            int distance = PageHasher.Distance(hashA, other);
            if (distance < bestDistance || (distance == bestDistance && Math.Abs(page - expected) < Math.Abs(best - expected)))
            {
                best = page;
                bestDistance = distance;
            }
        }

        return best >= 0 && bestDistance <= maxDistance ? new PageMatch(best, bestDistance) : new PageMatch(expected, null);
    }
}

public enum FactsWinner
{
    None,
    A,
    B,
}

public sealed record EditionFacts(string Format, long FileSizeBytes, int PageCount, int PageWidth, int PageHeight)
{
    public long PageArea => (long)PageWidth * PageHeight;

    public long BytesPerPage => PageCount > 0 ? FileSizeBytes / PageCount : 0;

    public string SizeLabel => FormatBytes(FileSizeBytes);

    public string ResolutionLabel => PageWidth > 0 && PageHeight > 0 ? $"{PageWidth} × {PageHeight}" : "unknown";

    public string BytesPerPageLabel => PageCount > 0 ? FormatBytes(BytesPerPage) + " / page" : "";

    public static string FormatBytes(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.0} MB",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0} KB",
        _ => $"{bytes} B",
    };
}

public static class EditionComparison
{
    public const double Margin = 1.05;

    public static FactsWinner HigherResolution(EditionFacts a, EditionFacts b) => Winner(a.PageArea, b.PageArea);

    public static FactsWinner LargerFile(EditionFacts a, EditionFacts b) => Winner(a.FileSizeBytes, b.FileSizeBytes);

    public static FactsWinner MorePages(EditionFacts a, EditionFacts b) => a.PageCount == b.PageCount ? FactsWinner.None : a.PageCount > b.PageCount ? FactsWinner.A : FactsWinner.B;

    private static FactsWinner Winner(long a, long b)
    {
        if (a <= 0 || b <= 0)
        {
            return FactsWinner.None;
        }

        if (a >= b * Margin)
        {
            return FactsWinner.A;
        }

        return b >= a * Margin ? FactsWinner.B : FactsWinner.None;
    }
}

public sealed class PageHashCache
{
    private readonly Func<int, long?> _compute;
    private readonly Dictionary<int, long?> _hashes = new();
    private readonly object _lock = new();

    public PageHashCache(int pageCount, Func<int, long?> compute)
    {
        PageCount = pageCount;
        _compute = compute;
    }

    public int PageCount { get; }

    public long? TryGet(int page)
    {
        lock (_lock)
        {
            return _hashes.TryGetValue(page, out var hash) ? hash : null;
        }
    }

    public bool IsKnown(int page)
    {
        lock (_lock)
        {
            return _hashes.ContainsKey(page);
        }
    }

    public long? Get(int page)
    {
        if (page < 0 || page >= PageCount)
        {
            return null;
        }

        lock (_lock)
        {
            if (_hashes.TryGetValue(page, out var known))
            {
                return known;
            }
        }

        long? hash = _compute(page);
        lock (_lock)
        {
            _hashes[page] = hash;
        }

        return hash;
    }
}
