using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace Paperbunkr.App.Services.LibrarySearch;

internal interface ILibraryViewScheduler
{
    void Schedule<T>(TimeSpan debounce, Func<CancellationToken, T> compute, Action<T> apply);

    void RunNow<T>(Func<CancellationToken, T> compute, Action<T> apply);

    void Debounce(string key, TimeSpan delay, Action action);
}

internal sealed class InlineLibraryViewScheduler : ILibraryViewScheduler
{
    public static readonly InlineLibraryViewScheduler Instance = new();

    public void Schedule<T>(TimeSpan debounce, Func<CancellationToken, T> compute, Action<T> apply) =>
        apply(compute(CancellationToken.None));

    public void RunNow<T>(Func<CancellationToken, T> compute, Action<T> apply) =>
        apply(compute(CancellationToken.None));

    public void Debounce(string key, TimeSpan delay, Action action) => action();
}

internal sealed class BackgroundLibraryViewScheduler : ILibraryViewScheduler
{
    private readonly Action<Action> _postToUi;
    private readonly Func<TimeSpan, Action, IDisposable> _startTimer;

    private long _generation;
    private CancellationTokenSource? _cts;
    private IDisposable? _debounceTimer;
    private readonly Dictionary<string, IDisposable> _keyedTimers = new();

    public BackgroundLibraryViewScheduler(Action<Action>? postToUi = null, Func<TimeSpan, Action, IDisposable>? startTimer = null)
    {
        _postToUi = postToUi ?? (action => Dispatcher.UIThread.Post(action, DispatcherPriority.Background));
        _startTimer = startTimer ?? StartDispatcherTimer;
    }

    public int StaleResultsDropped { get; private set; }

    public void Schedule<T>(TimeSpan debounce, Func<CancellationToken, T> compute, Action<T> apply)
    {
        long generation = Supersede(out var token);

        if (debounce <= TimeSpan.Zero)
        {
            StartJob(generation, token, compute, apply);
            return;
        }

        _debounceTimer = _startTimer(debounce, () =>
        {
            _debounceTimer = null;
            if (generation == _generation)
            {
                StartJob(generation, token, compute, apply);
            }
        });
    }

    public void RunNow<T>(Func<CancellationToken, T> compute, Action<T> apply)
    {
        Supersede(out var token);
        apply(compute(token));
    }

    public void Debounce(string key, TimeSpan delay, Action action)
    {
        if (_keyedTimers.Remove(key, out var existing))
        {
            existing.Dispose();
        }

        _keyedTimers[key] = _startTimer(delay, () =>
        {
            _keyedTimers.Remove(key);
            _ = Task.Run(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    DiagnosticsService.LogCrash($"LibraryViewScheduler.Debounce({key})", ex, isTerminating: false);
                }
            });
        });
    }

    private long Supersede(out CancellationToken token)
    {
        _cts?.Cancel();
        _debounceTimer?.Dispose();
        _debounceTimer = null;

        _cts = new CancellationTokenSource();
        token = _cts.Token;
        return ++_generation;
    }

    private void StartJob<T>(long generation, CancellationToken token, Func<CancellationToken, T> compute, Action<T> apply)
    {
        _ = Task.Run(() => compute(token), token).ContinueWith(
            task =>
            {
                if (task.IsCanceled || (task.IsFaulted && task.Exception!.GetBaseException() is OperationCanceledException))
                {
                    return;
                }

                if (task.IsFaulted)
                {
                    DiagnosticsService.LogCrash("LibraryViewScheduler.Compute", task.Exception!.GetBaseException(), isTerminating: false);
                    return;
                }

                T result = task.Result;
                _postToUi(() =>
                {
                    if (generation != _generation)
                    {
                        StaleResultsDropped++;
                        return;
                    }

                    apply(result);
                });
            },
            TaskScheduler.Default);
    }

    private static IDisposable StartDispatcherTimer(TimeSpan interval, Action tick)
    {
        var timer = new DispatcherTimer { Interval = interval };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            tick();
        };
        timer.Start();
        return new DispatcherTimerHandle(timer);
    }

    private sealed class DispatcherTimerHandle : IDisposable
    {
        private readonly DispatcherTimer _timer;

        public DispatcherTimerHandle(DispatcherTimer timer) => _timer = timer;

        public void Dispose() => _timer.Stop();
    }
}
