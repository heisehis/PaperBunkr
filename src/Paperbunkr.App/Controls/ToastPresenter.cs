using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Paperbunkr.App.Controls;

public sealed class ToastPresenter
{
    private const int MaxVisible = 3;

    private readonly Panel _stack;
    private readonly List<Control> _visible = new();
    private readonly Dictionary<Control, DispatcherTimer> _autoCloseTimers = new();

    private readonly Queue<(Control View, TimeSpan Expiration)> _queued = new();
    private Button? _moreChip;

    public event Action<Control>? Closed;

    public event Action? MoreRequested;

    public int QueuedCount => _queued.Count;

    public static readonly TimeSpan HoverResume = TimeSpan.FromSeconds(2);

    public ToastPresenter(Panel stack)
    {
        _stack = stack;
    }

    public void Show(Control view, TimeSpan expiration)
    {
        if (_visible.Count >= MaxVisible)
        {
            _queued.Enqueue((view, expiration));
            UpdateMoreChip();
            return;
        }

        Present(view, expiration);
    }

    private void Present(Control view, TimeSpan expiration)
    {
        view.Classes.Add("toast");
        Avalonia.Automation.AutomationProperties.SetLiveSetting(view, Avalonia.Automation.AutomationLiveSetting.Polite);
        _stack.Children.Add(view);
        _visible.Add(view);

        Dispatcher.UIThread.Post(() => view.Classes.Add("entered"));

        if (expiration > TimeSpan.Zero)
        {
            var timer = new DispatcherTimer { Interval = expiration };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                Close(view);
            };
            _autoCloseTimers[view] = timer;
            timer.Start();

            view.PointerEntered += (_, _) => timer.Stop();
            view.PointerExited += (_, _) =>
            {
                if (_visible.Contains(view))
                {
                    timer.Interval = HoverResume;
                    timer.Start();
                }
            };
        }
    }

    private void UpdateMoreChip()
    {
        if (_queued.Count == 0)
        {
            if (_moreChip is not null)
            {
                _stack.Children.Remove(_moreChip);
                _moreChip = null;
            }

            return;
        }

        if (_moreChip is null)
        {
            _moreChip = new Button { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };
            _moreChip.Classes.Add("ghost");
            _moreChip.Classes.Add("sm");
            _moreChip.Click += (_, _) => MoreRequested?.Invoke();
            _stack.Children.Insert(0, _moreChip);
        }

        _moreChip.Content = $"+{_queued.Count} more";
    }

    public void Close(Control view)
    {
        if (!_visible.Remove(view))
        {
            return;
        }

        if (_autoCloseTimers.Remove(view, out var autoCloseTimer))
        {
            autoCloseTimer.Stop();
        }

        view.Classes.Add("leaving");
        view.Classes.Remove("entered");
        Closed?.Invoke(view);

        DispatcherTimer.RunOnce(() => _stack.Children.Remove(view), MotionTokens.GetRevealExit() > TimeSpan.Zero ? MotionTokens.GetRevealExit() : TimeSpan.FromMilliseconds(1));

        if (_queued.Count > 0 && _visible.Count < MaxVisible)
        {
            var next = _queued.Dequeue();
            UpdateMoreChip();
            Present(next.View, next.Expiration);
        }
    }
}
