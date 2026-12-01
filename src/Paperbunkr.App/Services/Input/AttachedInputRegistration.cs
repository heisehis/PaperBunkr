using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Services.Input;

public sealed class AttachedInputRegistration : IDisposable
{
    private readonly Control _owner;
    private readonly InputScope _scope;
    private readonly Action<InputActionEventArgs> _handler;
    private readonly Func<InputContext>? _context;
    private readonly Func<Visual?>? _focusRoot;
    private IInputService _service;
    private IDisposable? _registration;
    private bool _disposed;

    public AttachedInputRegistration(
        Control owner, InputScope scope, Action<InputActionEventArgs> handler, Func<InputContext>? context = null, IInputService? service = null, Func<Visual?>? focusRoot = null)
    {
        _owner = owner;
        _scope = scope;
        _handler = handler;
        _context = context;
        _focusRoot = focusRoot;
        _service = service ?? NullInputService.Instance;
        owner.AttachedToVisualTree += OnAttached;
        owner.DetachedFromVisualTree += OnDetached;
        if (TopLevel.GetTopLevel(owner) is not null)
        {
            Register();
        }
    }

    public IInputService Service
    {
        get => _service;
        set
        {
            value ??= NullInputService.Instance;
            if (ReferenceEquals(value, _service))
            {
                return;
            }

            bool wasRegistered = _registration is not null;
            Release();
            _service = value;
            if (wasRegistered)
            {
                Register();
            }
        }
    }

    public bool IsRegistered => _registration is not null;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _owner.AttachedToVisualTree -= OnAttached;
        _owner.DetachedFromVisualTree -= OnDetached;
        Release();
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => Register();

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => Release();

    private void Register()
    {
        if (_disposed || _registration is not null)
        {
            return;
        }

        _registration = _service.Register(_scope, _handler, CurrentContext);
    }

    private void Release()
    {
        _registration?.Dispose();
        _registration = null;
    }

    private InputContext CurrentContext()
    {
        if (!_owner.IsEffectivelyVisible || FocusIsOutsideRoot())
        {
            return InputContext.None;
        }

        return _context?.Invoke() ?? InputContext.Always;
    }

    private bool FocusIsOutsideRoot()
    {
        if (_focusRoot?.Invoke() is not { } root)
        {
            return false;
        }

        var focused = TopLevel.GetTopLevel(_owner)?.FocusManager?.GetFocusedElement() as Visual;
        return focused is not null and not TopLevel && !ReferenceEquals(focused, root) && !root.IsVisualAncestorOf(focused);
    }
}
