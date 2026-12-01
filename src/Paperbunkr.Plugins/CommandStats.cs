using System.Globalization;

namespace Paperbunkr.Plugins;

public sealed record CommandStatsSnapshot(
    long Runs,
    long Failures,
    long TimedOut,
    long Dropped,
    TimeSpan Total,
    TimeSpan Max,
    TimeSpan Last)
{
    public TimeSpan Average => Runs == 0 ? TimeSpan.Zero : TimeSpan.FromTicks(Total.Ticks / Runs);

    public bool HasData => Runs > 0 || TimedOut > 0 || Dropped > 0;

    public string? Describe()
    {
        if (!HasData)
        {
            return null;
        }

        var parts = new List<string>();
        if (Runs > 0)
        {
            parts.Add($"{Runs} {(Runs == 1 ? "run" : "runs")}");
            parts.Add($"avg {Format(Average)}");
            parts.Add($"max {Format(Max)}");
        }

        if (Failures > 0)
        {
            parts.Add($"{Failures} failed");
        }

        if (TimedOut > 0)
        {
            parts.Add($"{TimedOut} timed out");
        }

        if (Dropped > 0)
        {
            parts.Add($"{Dropped} dropped");
        }

        return string.Join(" · ", parts);
    }

    public static string Format(TimeSpan duration) =>
        duration.TotalSeconds >= 1
            ? $"{duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s"
            : $"{Math.Round(duration.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)} ms";
}

public sealed class CommandStats
{
    private readonly object _gate = new();
    private long _runs;
    private long _failures;
    private long _timedOut;
    private long _dropped;
    private TimeSpan _total;
    private TimeSpan _max;
    private TimeSpan _last;

    public void RecordRun(TimeSpan duration, bool failed)
    {
        lock (_gate)
        {
            _runs++;
            if (failed)
            {
                _failures++;
            }

            _total += duration;
            _last = duration;
            if (duration > _max)
            {
                _max = duration;
            }
        }
    }

    public void RecordTimeout()
    {
        lock (_gate)
        {
            _timedOut++;
        }
    }

    public void RecordDropped()
    {
        lock (_gate)
        {
            _dropped++;
        }
    }

    public CommandStatsSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new CommandStatsSnapshot(_runs, _failures, _timedOut, _dropped, _total, _max, _last);
        }
    }
}
