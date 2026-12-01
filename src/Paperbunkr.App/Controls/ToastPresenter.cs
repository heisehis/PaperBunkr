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

    public event Action<Control>? Closed;

    public ToastPresenter(Panel stack)
    {
        _stack = stack;
    }

    public void Show(Control view, TimeSpan expiration)
    {
        if (_visible.Count >= MaxVisible)
        {
            Close(_visible[0]);
        }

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
        }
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
    }
}
