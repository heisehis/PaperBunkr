using System;
using System.Linq;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Paperbunkr.App.Services.Input;

public sealed class InputHost : IDisposable
{
    private readonly TopLevel _topLevel;
    private readonly IInputService _service;
    private bool _disposed;

    private InputHost(TopLevel topLevel, IInputService service)
    {
        _topLevel = topLevel;
        _service = service;
        TextEntryMode.Install();
        topLevel.AddHandler(InputElement.KeyDownEvent, OnTextKeyDown, RoutingStrategies.Tunnel);
        topLevel.AddHandler(InputElement.PointerPressedEvent, OnTextPressed, RoutingStrategies.Tunnel);
        topLevel.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        topLevel.AddHandler(InputElement.PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
        topLevel.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
    }

    public static InputHost Attach(TopLevel topLevel, IInputService service) => new(topLevel, service);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _topLevel.RemoveHandler(InputElement.KeyDownEvent, OnTextKeyDown);
        _topLevel.RemoveHandler(InputElement.PointerPressedEvent, OnTextPressed);
        _topLevel.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        _topLevel.RemoveHandler(InputElement.PointerWheelChangedEvent, OnWheel);
        _topLevel.RemoveHandler(InputElement.PointerPressedEvent, OnPressed);
    }

    private void OnTextKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && TextEntryMode.HandleKeyDown(_topLevel, e))
        {
            e.Handled = true;
        }
    }

    private void OnTextPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.Handled && e.Source is Avalonia.Visual source && _topLevel.FocusManager?.GetFocusedElement() is Avalonia.Visual focused
            && source.GetSelfAndVisualAncestors().Any(a => ReferenceEquals(a, focused)))
        {
            TextEntryMode.HandlePointerPressed(_topLevel);
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && !TextEntryMode.IsRedirecting)
        {
            _service.ProcessKeyDown(e);
        }
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.Handled)
        {
            _service.ProcessPointerWheel(e);
        }
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.Handled)
        {
            _service.ProcessPointerPressed(e);
        }
    }
}
