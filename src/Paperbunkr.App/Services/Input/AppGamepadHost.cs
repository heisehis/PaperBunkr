using System;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Paperbunkr.App.Services.Input;

public sealed class AppGamepadHost : IDisposable
{
    private readonly Window _window;
    private readonly IInputService _input;
    private readonly GamepadPoller _poller;
    private readonly DispatcherTimer _supervisor;
    private bool _disposed;

    public AppGamepadHost(Window window, IInputService input, IGamepadSource source)
    {
        _window = window;
        _input = input;
        _poller = new GamepadPoller(source, (state, elapsed) => _input.ProcessGamepad(state, elapsed), _input.ResetGamepad);
        _input.GamepadEnabledChanged += OnEnabledChanged;
        _window.PropertyChanged += OnWindowPropertyChanged;

        _supervisor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _supervisor.Tick += (_, _) => Update();
        _supervisor.Start();
        Update();
    }

    internal GamepadPoller Poller => _poller;

    public void Update()
    {
        if (_disposed)
        {
            return;
        }

        if (_input.GamepadEnabled && _window.IsActive)
        {
            _poller.Start();
        }
        else
        {
            _poller.Stop();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _supervisor.Stop();
        _poller.Stop();
        _input.GamepadEnabledChanged -= OnEnabledChanged;
        _window.PropertyChanged -= OnWindowPropertyChanged;
    }

    private void OnEnabledChanged(object? sender, EventArgs e) => Update();

    private void OnWindowPropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.IsActiveProperty)
        {
            Update();
        }
    }
}
