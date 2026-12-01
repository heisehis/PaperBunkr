using System;
using System.Collections.Generic;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public sealed class NullInputService : IInputService
{
    private sealed class NoopDisposable : IDisposable
    {
        public void Dispose()
        {
        }
    }

    public static readonly NullInputService Instance = new();

    private static readonly NoopDisposable Noop = new();

    private NullInputService()
    {
    }

#pragma warning disable CS0067
    public event EventHandler<InputActionEventArgs>? ActionTriggered;

    public event EventHandler? BindingsChanged;

    public event EventHandler? GamepadActivity;

    public event EventHandler? GamepadEnabledChanged;
#pragma warning restore CS0067

    public bool GamepadEnabled { get; set; }

    public IInputActionCatalog Actions { get; } = new InputActionCatalog();

    public InputTuning Tuning { get; } = new();

    public bool ProcessKeyDown(KeyEventArgs e) => false;

    public bool ProcessKey(Key key, KeyModifiers modifiers) => false;

    public bool ProcessPointerWheel(PointerWheelEventArgs e) => false;

    public bool ProcessPointerPressed(PointerPressedEventArgs e) => false;

    public bool ProcessGamepad(GamepadState state, TimeSpan elapsed) => false;

    public void ResetGamepad()
    {
    }

    public IDisposable BeginGamepadCapture(Action<GamepadInput> onInput) => Noop;

    public bool Dispatch(InputAction action, InputPayload payload = default) => false;

    public IDisposable Register(InputScope scope, Action<InputActionEventArgs> handler, Func<InputContext>? context = null) => Noop;

    public IReadOnlyList<InputBinding> GetBindings(InputAction action) => [];

    public void SetBindings(InputAction action, IReadOnlyList<InputBinding> bindings)
    {
    }

    public void ResetBindings(InputAction action)
    {
    }

    public void ResetAll()
    {
    }

    public IReadOnlyList<InputConflict> FindConflicts(InputAction action, InputBinding binding) => [];
}

public static class InputServiceLocator
{
    public static IInputService Current { get; set; } = NullInputService.Instance;
}
