using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Services.Reader;

public sealed class ReadingSessionClock
{
    public static readonly TimeSpan IdleCutoff = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan NewVisitAfter = TimeSpan.FromMinutes(30);

    public const int MinPagesForPace = 3;

    public static readonly TimeSpan MinActiveForPace = TimeSpan.FromMinutes(2);

    private readonly HashSet<(int IssueId, int PageIndex)> _pages = new();
    private DateTime? _lastTick;
    private DateTime _lastInput;
    private DateTime? _awaySince;
    private bool _wasBreak;

    public TimeSpan ActiveTime { get; private set; }

    public TimeSpan ActiveSinceBreak { get; private set; }

    public int PagesViewed => _pages.Count;

    public double? PagesPerMinute =>
        _pages.Count >= MinPagesForPace && ActiveTime >= MinActiveForPace ? _pages.Count / ActiveTime.TotalMinutes : null;

    public event Action? BreakStarted;

    public void NoteInput(DateTime now)
    {
        _lastInput = now;
    }

    public void NotePageViewed(int issueId, int pageIndex)
    {
        _pages.Add((issueId, pageIndex));
    }

    public void Tick(DateTime now, bool present)
    {
        if (_lastTick is null)
        {
            _lastTick = now;
            _lastInput = now;
            if (!present)
            {
                _awaySince = now;
            }

            return;
        }

        var elapsed = now - _lastTick.Value;
        _lastTick = now;
        if (elapsed <= TimeSpan.Zero)
        {
            return;
        }

        if (!present)
        {
            _awaySince ??= now - elapsed;
            if (now - _awaySince.Value >= NewVisitAfter)
            {
                Reset(now);
            }
            else if (!_wasBreak && now - _awaySince.Value >= IdleCutoff)
            {
                StartBreak();
            }

            return;
        }

        if (_awaySince is not null)
        {
            bool longAway = now - _awaySince.Value >= IdleCutoff;
            _awaySince = null;
            if (longAway && !_wasBreak)
            {
                StartBreak();
            }

            _lastInput = now;
            _wasBreak = false;
            return;
        }

        var idleFor = now - _lastInput;
        var credited = idleFor <= IdleCutoff
            ? elapsed
            : TimeSpan.Zero;
        if (idleFor > IdleCutoff && idleFor - elapsed < IdleCutoff)
        {
            credited = IdleCutoff - (idleFor - elapsed);
        }

        if (credited > TimeSpan.Zero)
        {
            ActiveTime += credited;
            ActiveSinceBreak += credited;
            _wasBreak = false;
        }
        else if (!_wasBreak)
        {
            StartBreak();
        }
    }

    public void Reset(DateTime now)
    {
        _pages.Clear();
        ActiveTime = TimeSpan.Zero;
        ActiveSinceBreak = TimeSpan.Zero;
        _lastTick = now;
        _lastInput = now;
        _awaySince = null;
        _wasBreak = false;
    }

    private void StartBreak()
    {
        _wasBreak = true;
        ActiveSinceBreak = TimeSpan.Zero;
        BreakStarted?.Invoke();
    }
}

public static class SessionHudFormatter
{
    public static string Format(TimeSpan activeTime, int pagesViewed, double? pagesPerMinute, int remainingPages)
    {
        var parts = new List<string> { FormatDuration(activeTime), pagesViewed == 1 ? "1 page" : $"{pagesViewed} pages" };
        if (pagesPerMinute is { } pace)
        {
            parts.Add($"{pace:0.0}/min");
            if (EstimateLeft(remainingPages, pace) is { } left)
            {
                parts.Add(left);
            }
        }

        return string.Join(" · ", parts);
    }

    public static string FormatDuration(TimeSpan span)
    {
        int minutes = (int)Math.Floor(span.TotalMinutes);
        if (minutes < 1)
        {
            return "<1 min";
        }

        return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min";
    }

    public static string? EstimateLeft(int remainingPages, double pagesPerMinute)
    {
        if (remainingPages <= 0 || pagesPerMinute <= 0)
        {
            return null;
        }

        double minutes = remainingPages / pagesPerMinute;
        return minutes < 1 ? "<1 min left" : $"~{FormatDuration(TimeSpan.FromMinutes(minutes))} left";
    }
}

public sealed class BreakNudgePolicy
{
    public static readonly TimeSpan SnoozeLength = TimeSpan.FromMinutes(10);

    private TimeSpan _nextDue;
    private TimeSpan _interval;

    public BreakNudgePolicy(TimeSpan interval)
    {
        _interval = interval;
        _nextDue = interval;
    }

    public void SetInterval(TimeSpan interval)
    {
        _interval = interval;
        if (_nextDue > interval)
        {
            _nextDue = interval;
        }
    }

    public bool ShouldNudge(TimeSpan activeSinceBreak, bool nudgeOpen)
    {
        if (nudgeOpen || activeSinceBreak < _nextDue)
        {
            return false;
        }

        _nextDue = activeSinceBreak + _interval;
        return true;
    }

    public void Snooze(TimeSpan activeSinceBreak) => _nextDue = activeSinceBreak + SnoozeLength;

    public void Reset() => _nextDue = _interval;
}
