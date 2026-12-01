using System;
using Avalonia.Threading;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public interface IToastHost
{
    void Show(ToastRequest toast);

    void Close(ToastRequest toast);
}

public sealed class DispatcherToastHost : IToastHost
{
    private readonly Action<ToastRequest> _show;
    private readonly Action<ToastRequest> _close;
    private readonly Func<bool> _isOnUiThread;
    private readonly Action<Action> _post;

    public DispatcherToastHost(Action<ToastRequest> show, Action<ToastRequest> close, Func<bool>? isOnUiThread = null, Action<Action>? post = null)
    {
        _show = show;
        _close = close;
        _isOnUiThread = isOnUiThread ?? (() => Dispatcher.UIThread.CheckAccess());
        _post = post ?? (a => Dispatcher.UIThread.Post(a));
    }

    public void Show(ToastRequest toast) => Run(() => _show(toast));

    public void Close(ToastRequest toast) => Run(() => _close(toast));

    private void Run(Action action)
    {
        if (_isOnUiThread())
        {
            action();
        }
        else
        {
            _post(action);
        }
    }
}
