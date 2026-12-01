using System;
using System.Collections.Generic;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public interface IInputService
{
    event EventHandler<InputActionEventArgs>? ActionTriggered;

    event EventHandler? BindingsChanged;

    event EventHandler? GamepadActivity;

    bool GamepadEnabled { get; set; }

    event EventHandler? GamepadEnabledChanged;

    IInputActionCatalog Actions { get; }

    InputTuning Tuning { get; }

    bool ProcessKeyDown(KeyEventArgs e);

    bool ProcessKey(Key key, KeyModifiers modifiers);

    bool ProcessPointerWheel(PointerWheelEventArgs e);

    bool ProcessPointerPressed(PointerPressedEventArgs e);

    bool ProcessGamepad(GamepadState state, TimeSpan elapsed);

    void ResetGamepad();

    IDisposable BeginGamepadCapture(Action<GamepadInput> onInput);

    bool Dispatch(InputAction action, InputPayload payload = default);

    IDisposable Register(InputScope scope, Action<InputActionEventArgs> handler, Func<InputContext>? context = null);

    IReadOnlyList<InputBinding> GetBindings(InputAction action);

    void SetBindings(InputAction action, IReadOnlyList<InputBinding> bindings);

    void ResetBindings(InputAction action);

    void ResetAll();

    IReadOnlyList<InputConflict> FindConflicts(InputAction action, InputBinding binding);
}
