using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace Paperbunkr.App.Services;

public sealed class FreezeWatchdogService : IDisposable
{
    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan DefaultStallThreshold = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan DefaultFreezeThreshold = TimeSpan.FromSeconds(30);

    public const int MaxStackCapturesPerSession = 3;

    private readonly object _lock = new();
    private readonly TimeSpan _pollInterval;
    private readonly TimeSpan _stallThreshold;
    private readonly TimeSpan _freezeThreshold;
    private readonly Func<TimeSpan, bool> _pingUiThread;
    private readonly Func<DateTime> _clock;
    private readonly Func<bool> _isDebuggerAttached;
    private readonly IFreezeDialog _dialog;
    private readonly Action<string> _logMilestone;
    private readonly Action _logFreeze;
    private readonly Action _captureStack;
    private readonly Action<TimeSpan>? _onRecoveredAfterFreeze;
    private readonly Action<int> _exit;

    private DateTime _lastResponse;
    private DateTime _armFrom;
    private DateTime? _lastTick;
    private bool _stallReported;
    private bool _frozeThisEpisode;
    private bool _dialogOpen;
    private int _stackCaptures;
    private Thread? _thread;
    private volatile bool _running;

    public FreezeWatchdogService(
        Func<TimeSpan, bool>? pingUiThread = null,
        IFreezeDialog? dialog = null,
        Func<DateTime>? clock = null,
        TimeSpan? pollInterval = null,
        TimeSpan? stallThreshold = null,
        TimeSpan? freezeThreshold = null,
        Func<bool>? isDebuggerAttached = null,
        Action<string>? logMilestone = null,
        Action? logFreeze = null,
        Action? captureStack = null,
        Action<TimeSpan>? onRecoveredAfterFreeze = null,
        Action<int>? exit = null)
    {
        _pingUiThread = pingUiThread ?? DefaultPingUiThread;
        _dialog = dialog ?? new NativeFreezeDialog();
        _clock = clock ?? (() => DateTime.UtcNow);
        _pollInterval = pollInterval ?? DefaultPollInterval;
        _stallThreshold = stallThreshold ?? DefaultStallThreshold;
        _freezeThreshold = freezeThreshold ?? DefaultFreezeThreshold;
        _isDebuggerAttached = isDebuggerAttached ?? (() => Debugger.IsAttached);
        _logMilestone = logMilestone ?? DiagnosticsService.LogMilestone;
        _logFreeze = logFreeze ?? (() => DiagnosticsService.LogCrash("FreezeWatchdog", exception: null, isTerminating: false));
        _captureStack = captureStack ?? (() => Task.Run(TryCaptureManagedStack));
        _onRecoveredAfterFreeze = onRecoveredAfterFreeze;
        _exit = exit ?? Environment.Exit;

        _lastResponse = _armFrom = _clock();
    }

    public void Start()
    {
        if (_running)
        {
            return;
        }

        _running = true;
        lock (_lock)
        {
            _lastResponse = _armFrom = _clock();
            _lastTick = null;
        }

        _thread = new Thread(RunLoop)
        {
            IsBackground = true,
            Priority = ThreadPriority.Highest,
            Name = "Paperbunkr Freeze Watchdog",
        };
        _thread.Start();
    }

    public void Stop() => _running = false;

    public void Dispose() => Stop();

    private void RunLoop()
    {
        while (_running)
        {
            Tick();
            Thread.Sleep(_pollInterval);
        }
    }

    internal void Tick()
    {
        bool responded;
        try
        {
            responded = _isDebuggerAttached() || _pingUiThread(_pollInterval);
        }
        catch
        {
            responded = false;
        }

        var actions = new List<Action>();
        lock (_lock)
        {
            DateTime now = _clock();
            bool slept = _lastTick is { } previous && now - previous > _stallThreshold;
            _lastTick = now;

            if (slept)
            {
                ResetEpisode(now);
            }
            else if (responded)
            {
                if (_stallReported || _frozeThisEpisode)
                {
                    TimeSpan duration = now - _lastResponse;
                    actions.Add(() => _logMilestone($"FreezeWatchdog: UI thread recovered after {FreezeDurationText.Format(duration)}"));
                    if (_frozeThisEpisode)
                    {
                        if (_dialogOpen)
                        {
                            actions.Add(_dialog.RequestClose);
                        }

                        if (_onRecoveredAfterFreeze is { } onRecovered)
                        {
                            actions.Add(() => onRecovered(duration));
                        }
                    }
                }

                ResetEpisode(now);
            }
            else
            {
                if (!_stallReported && now - _lastResponse > _stallThreshold)
                {
                    _stallReported = true;
                    string stalledFor = FreezeDurationText.Format(_stallThreshold);
                    actions.Add(() => _logMilestone($"FreezeWatchdog: UI thread stalled (no answer for {stalledFor})"));
                    if (_stackCaptures < MaxStackCapturesPerSession)
                    {
                        _stackCaptures++;
                        actions.Add(_captureStack);
                    }
                }

                if (!_dialogOpen && now - _armFrom > _freezeThreshold)
                {
                    if (!_frozeThisEpisode)
                    {
                        actions.Add(_logFreeze);
                    }

                    _frozeThisEpisode = true;
                    _dialogOpen = true;
                    actions.Add(() => _dialog.Show(ElapsedSinceLastResponse, OnDialogClosed));
                }
            }
        }

        foreach (Action action in actions)
        {
            try
            {
                action();
            }
            catch
            {
            }
        }
    }

    private void ResetEpisode(DateTime now)
    {
        _lastResponse = now;
        _armFrom = now;
        _stallReported = false;
        _frozeThisEpisode = false;
    }

    private TimeSpan ElapsedSinceLastResponse()
    {
        lock (_lock)
        {
            return _clock() - _lastResponse;
        }
    }

    private void OnDialogClosed(FreezeDialogResult result)
    {
        lock (_lock)
        {
            _dialogOpen = false;
            if (result == FreezeDialogResult.KeepWaiting)
            {
                _armFrom = _clock();
            }
        }

        try
        {
            switch (result)
            {
                case FreezeDialogResult.KeepWaiting:
                    _logMilestone("FreezeWatchdog: user chose Keep waiting");
                    break;
                case FreezeDialogResult.Close:
                    _logMilestone("FreezeWatchdog: user chose Close Paperbunkr");
                    _exit(1);
                    break;
            }
        }
        catch
        {
        }
    }

    private static bool DefaultPingUiThread(TimeSpan timeout)
    {
        using var responded = new ManualResetEventSlim(false);
        try
        {
            Dispatcher.UIThread.Post(() => responded.Set(), DispatcherPriority.Send);
        }
        catch
        {
            return false;
        }

        return responded.Wait(timeout);
    }

    private static void TryCaptureManagedStack()
    {
        try
        {
            string? tool = ResolveDotnetStackPath();
            if (tool is null)
            {
                DiagnosticsService.LogMilestone("FreezeWatchdog: dotnet-stack not found - no managed stack captured");
                return;
            }

            string outPath = System.IO.Path.Combine(
                DiagnosticsService.LogDirectory,
                $"freeze-stack-{DateTime.Now:yyyyMMdd-HHmmss}.txt");

            var psi = new ProcessStartInfo(tool)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "report", "-p", Environment.ProcessId.ToString() },
            };

            using var proc = Process.Start(psi);
            if (proc is null)
            {
                return;
            }

            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(30_000);
            System.IO.File.WriteAllText(outPath, output);
            DiagnosticsService.LogMilestone($"FreezeWatchdog: managed stack captured -> {System.IO.Path.GetFileName(outPath)}");
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"FreezeWatchdog: managed stack capture failed - {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static string? ResolveDotnetStackPath()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] candidates =
        {
            System.IO.Path.Combine(home, ".dotnet", "tools", "dotnet-stack.exe"),
            System.IO.Path.Combine(home, ".dotnet", "tools", "dotnet-stack"),
        };

        foreach (string candidate in candidates)
        {
            if (System.IO.File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "dotnet-stack";
    }
}
