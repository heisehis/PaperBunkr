using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class CoverAspectRatioStore
{
    private const double Epsilon = 0.01;

    private const int FlushDebounceMs = 1500;
    private const int EventDebounceMs = 500;

    private static readonly ConcurrentDictionary<int, double> s_ratios = new();
    private static readonly object s_pendingLock = new();
    private static readonly HashSet<int> s_pending = new();

    private static readonly Timer s_flushTimer = new(_ => Flush());
    private static readonly Timer s_eventTimer = new(_ => RatiosLearned?.Invoke(null, EventArgs.Empty));

    internal static Func<PaperbunkrDbContext>? ContextFactory { get; set; }

    public static event EventHandler? RatiosLearned;

    public static double? Get(int issueId) => s_ratios.TryGetValue(issueId, out var r) ? r : null;

    public static void Prime(IEnumerable<(int IssueId, double Ratio)> known)
    {
        foreach (var (id, ratio) in known)
        {
            if (ratio > 0 && !double.IsNaN(ratio) && !double.IsInfinity(ratio))
            {
                s_ratios[id] = ratio;
            }
        }
    }

    public static void Report(int issueId, double pixelWidth, double pixelHeight)
    {
        if (pixelWidth > 0 && pixelHeight > 0)
        {
            ReportRatio(issueId, pixelWidth / pixelHeight);
        }
    }

    public static void ReportRatio(int issueId, double ratio)
    {
        if (ratio <= 0 || double.IsNaN(ratio) || double.IsInfinity(ratio))
        {
            return;
        }

        if (s_ratios.TryGetValue(issueId, out var existing) && Math.Abs(existing - ratio) < Epsilon)
        {
            return;
        }

        s_ratios[issueId] = ratio;
        lock (s_pendingLock)
        {
            s_pending.Add(issueId);
        }

        s_flushTimer.Change(FlushDebounceMs, Timeout.Infinite);
        s_eventTimer.Change(EventDebounceMs, Timeout.Infinite);
    }

    private static void Flush()
    {
        var factory = ContextFactory;
        if (factory is null)
        {
            return;
        }

        int[] ids;
        lock (s_pendingLock)
        {
            if (s_pending.Count == 0)
            {
                return;
            }

            ids = s_pending.ToArray();
            s_pending.Clear();
        }

        try
        {
            using var context = factory();
            var rows = context.Issues.Where(i => ids.Contains(i.Id)).ToList();
            foreach (var row in rows)
            {
                if (s_ratios.TryGetValue(row.Id, out var ratio))
                {
                    row.CoverAspectRatio = ratio;
                }
            }

            context.SaveChanges();
        }
        catch (Exception)
        {
            lock (s_pendingLock)
            {
                foreach (int id in ids)
                {
                    s_pending.Add(id);
                }
            }
        }
    }

    internal static void ResetForTests()
    {
        s_ratios.Clear();
        lock (s_pendingLock)
        {
            s_pending.Clear();
        }

        s_flushTimer.Change(Timeout.Infinite, Timeout.Infinite);
        s_eventTimer.Change(Timeout.Infinite, Timeout.Infinite);
        RatiosLearned = null;
        ContextFactory = null;
    }

    internal static void FlushNowForTests() => Flush();
}
