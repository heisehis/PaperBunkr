using System;
using System.Collections.Generic;
using Avalonia.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    private static readonly TimeSpan SessionTickInterval = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan NudgeToastLifetime = TimeSpan.FromMinutes(2);

    private ReadingSessionClock? _sessionClockField;
    private DispatcherTimer? _sessionTimer;
    private bool _userPresent;

    internal Func<DateTime> NowProvider { get; set; } = () => DateTime.Now;

    private ReadingSessionClock SessionClock => _sessionClockField ??= CreateSessionClock();

    private ReadingSessionClock CreateSessionClock()
    {
        var clock = new ReadingSessionClock();
        clock.BreakStarted += OnBreakStarted;
        return clock;
    }

    internal ReadingSessionClock Session => SessionClock;

    public void SetUserPresent(bool present)
    {
        if (_userPresent == present)
        {
            return;
        }

        _userPresent = present;
        if (present)
        {
            SessionClock.NoteInput(NowProvider());
        }
    }

    private TimeSpan _issueActiveBaseline;

    private void MarkIssueActiveTimeStart() => _issueActiveBaseline = SessionClock.ActiveTime;

    private int TakeIssueActiveSeconds()
    {
        SessionClock.Tick(NowProvider(), _userPresent);
        var active = SessionClock.ActiveTime;
        var forIssue = active >= _issueActiveBaseline ? active - _issueActiveBaseline : active;
        _issueActiveBaseline = active;
        return (int)Math.Floor(forIssue.TotalSeconds);
    }

    public void NoteReaderInput() => SessionClock.NoteInput(NowProvider());

    [ObservableProperty]
    private bool _isSessionHudVisible;

    [ObservableProperty]
    private string _sessionHudText = string.Empty;

    private bool? _configuredSessionHud;

    [RelayCommand]
    private void ToggleSessionHud()
    {
        IsSessionHudVisible = !IsSessionHudVisible;
        UpdateSessionHud();
    }

    private void UpdateSessionHud()
    {
        if (!IsSessionHudVisible)
        {
            return;
        }

        int lastPage = _storyEndIndex >= 0 ? _storyEndIndex : PageCount - 1;
        int remaining = Math.Max(0, lastPage - _currentPageIndex);
        SessionHudText = SessionHudFormatter.Format(SessionClock.ActiveTime, SessionClock.PagesViewed, SessionClock.PagesPerMinute, remaining);
    }

    private void NoteSessionPage(int pageIndex)
    {
        if (_loadedIssueId is int issueId)
        {
            SessionClock.NotePageViewed(issueId, pageIndex);
            SessionClock.NoteInput(NowProvider());
        }
    }

    private BreakNudgePolicy _nudgePolicy = new(TimeSpan.FromMinutes(20));
    private bool _breakNudgesEnabled;
    private ToastRequest? _nudgeToast;
    private DateTime _nudgeShownAt;

    public event Action<ToastRequest>? ToastCloseRequested;

    private void OnBreakStarted()
    {
        _nudgePolicy.Reset();
        CloseNudgeToast();
    }

    private void EvaluateBreakNudge()
    {
        if (!_breakNudgesEnabled || !_userPresent)
        {
            return;
        }

        var now = NowProvider();
        bool open = _nudgeToast is not null && now - _nudgeShownAt < NudgeToastLifetime;
        if (!open && _nudgeToast is not null)
        {
            CloseNudgeToast();
        }

        if (!_nudgePolicy.ShouldNudge(SessionClock.ActiveSinceBreak, open))
        {
            return;
        }

        _nudgeToast = new ToastRequest(
            "Time for a break",
            "Look at something 20 feet away for 20 seconds.",
            ToastSeverity.Info,
            [new ToastAction("Snooze 10 min", SnoozeBreakNudgeCommand)]);
        _nudgeShownAt = now;
        ToastRequested?.Invoke(_nudgeToast);
    }

    [RelayCommand]
    private void SnoozeBreakNudge()
    {
        _nudgePolicy.Snooze(SessionClock.ActiveSinceBreak);
        CloseNudgeToast();
    }

    private void CloseNudgeToast()
    {
        if (_nudgeToast is { } toast)
        {
            _nudgeToast = null;
            ToastCloseRequested?.Invoke(toast);
        }
    }

    private bool _warmShiftEnabled;
    private int _warmShiftStrength;
    private int _warmShiftStart = 1260;
    private int _warmShiftEnd = 420;
    private bool? _warmShiftForced;

    [ObservableProperty]
    private double _warmth;

    [RelayCommand]
    private void ToggleWarmShift()
    {
        _warmShiftForced = Warmth <= 0;
        RecomputeWarmth();
        ToastRequested?.Invoke(new ToastRequest(_warmShiftForced == true ? "Warm tint on" : "Warm tint off"));
    }

    private void RecomputeWarmth()
    {
        bool on = _warmShiftForced
            ?? (_warmShiftEnabled && WarmShiftSchedule.IsActive(TimeOnly.FromDateTime(NowProvider()), _warmShiftStart, _warmShiftEnd));
        Warmth = on ? WarmShiftSchedule.WarmthFor(_warmShiftStrength) : 0;
    }

    private void ApplyComfortSettings(AppSettings appSettings, AppSettings effective)
    {
        _breakNudgesEnabled = appSettings.BreakNudgesEnabled;
        _nudgePolicy.SetInterval(TimeSpan.FromMinutes(Math.Clamp(appSettings.BreakNudgeIntervalMinutes, 10, 60)));
        if (!_breakNudgesEnabled)
        {
            CloseNudgeToast();
        }

        _warmShiftEnabled = effective.WarmShiftEnabled;
        _warmShiftStrength = effective.WarmShiftStrength;
        _warmShiftStart = appSettings.WarmShiftStartMinutes;
        _warmShiftEnd = appSettings.WarmShiftEndMinutes;
        RecomputeWarmth();

        if (_configuredSessionHud != effective.ShowSessionHud)
        {
            _configuredSessionHud = effective.ShowSessionHud;
            IsSessionHudVisible = effective.ShowSessionHud;
            UpdateSessionHud();
        }
    }

    private void StartSessionTimer()
    {
        if (_sessionTimer is null)
        {
            _sessionTimer = new DispatcherTimer { Interval = SessionTickInterval };
            _sessionTimer.Tick += OnSessionTick;
        }

        if (!_sessionTimer.IsEnabled)
        {
            _sessionTimer.Start();
        }
    }

    internal void OnSessionTick(object? sender, EventArgs e)
    {
        var now = NowProvider();
        if (_loadedIssueId is int issueId && PageCount > 0 && _userPresent)
        {
            SessionClock.NotePageViewed(issueId, _currentPageIndex);
        }

        SessionClock.Tick(now, _userPresent);
        UpdateSessionHud();
        EvaluateBreakNudge();
        RecomputeWarmth();
    }

    private void EndComfortVisit()
    {
        _sessionTimer?.Stop();
        SessionClock.Reset(NowProvider());
        _nudgePolicy.Reset();
        CloseNudgeToast();
        _warmShiftForced = null;
        RecomputeWarmth();
        SessionHudText = string.Empty;
    }
}
