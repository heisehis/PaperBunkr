using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Paperbunkr.ScrollHarness;

internal sealed class EfUiThreadMonitor : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
    internal readonly record struct Hit(string Scope, double Ms, string Sql);

    private static readonly object Gate = new();
    private static readonly List<Hit> UiHits = new();
    private static readonly List<IDisposable> Subscriptions = new();
    private static int s_uiThreadId;
    private static int s_offThreadCount;
    private static double s_offThreadMs;

    public static string Scope { get; set; } = "";

    public static void Install()
    {
        s_uiThreadId = Environment.CurrentManagedThreadId;
        var monitor = new EfUiThreadMonitor();
        Subscriptions.Add(DiagnosticListener.AllListeners.Subscribe(monitor));
    }

    public static List<Hit> TakeUiHits()
    {
        lock (Gate)
        {
            var copy = UiHits.ToList();
            UiHits.Clear();
            return copy;
        }
    }

    public static (int Count, double Ms) TakeOffThread()
    {
        lock (Gate)
        {
            var result = (s_offThreadCount, s_offThreadMs);
            s_offThreadCount = 0;
            s_offThreadMs = 0;
            return result;
        }
    }

    public void OnNext(DiagnosticListener value)
    {
        if (value.Name == DbLoggerCategory.Name)
        {
            lock (Gate)
            {
                Subscriptions.Add(value.Subscribe(this));
            }
        }
    }

    public void OnNext(KeyValuePair<string, object?> value)
    {
        double ms;
        string sql;
        if (value.Key == RelationalEventId.CommandExecuted.Name && value.Value is CommandExecutedEventData executed && executed.Result is not DbDataReader)
        {
            ms = executed.Duration.TotalMilliseconds;
            sql = executed.Command.CommandText;
        }
        else if (value.Key == RelationalEventId.DataReaderDisposing.Name && value.Value is DataReaderDisposingEventData reader)
        {
            ms = reader.Duration.TotalMilliseconds;
            sql = reader.Command.CommandText;
        }
        else
        {
            return;
        }

        lock (Gate)
        {
            if (Environment.CurrentManagedThreadId == s_uiThreadId)
            {
                UiHits.Add(new Hit(Scope, ms, Squash(sql)));
            }
            else
            {
                s_offThreadCount++;
                s_offThreadMs += ms;
            }
        }
    }

    public void OnError(Exception error)
    {
    }

    public void OnCompleted()
    {
    }

    private static string Squash(string sql)
    {
        string flat = string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return flat.Length > 110 ? flat[..110] : flat;
    }

    public static void PrintSummary(string title, List<Hit> hits)
    {
        if (hits.Count == 0)
        {
            Console.WriteLine($"  EF on UI thread during {title}: none");
            return;
        }

        Console.WriteLine($"  EF on UI thread during {title}: {hits.Count} commands, {hits.Sum(h => h.Ms):F0} ms");
        foreach (var group in hits.GroupBy(h => (h.Scope, h.Sql)).OrderByDescending(g => g.Sum(h => h.Ms)).Take(8))
        {
            Console.WriteLine($"    {group.Sum(h => h.Ms),7:F1} ms  x{group.Count(),-4} [{group.Key.Scope}] {group.Key.Sql}");
        }
    }
}
