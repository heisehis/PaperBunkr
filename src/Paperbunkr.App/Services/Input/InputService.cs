using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public sealed class InputService : IInputService
{
    private sealed class Registration(InputScope scope, Action<InputActionEventArgs> handler, Func<InputContext>? context, long sequence)
    {
        public InputScope Scope { get; } = scope;

        public Action<InputActionEventArgs> Handler { get; } = handler;

        public Func<InputContext>? Context { get; } = context;

        public long Sequence { get; } = sequence;
    }

    private sealed class ActiveScope(InputScope scope, List<(Registration Registration, InputContext? Context)> registrations)
    {
        public InputScope Scope { get; } = scope;

        public List<(Registration Registration, InputContext? Context)> Entries { get; } = registrations;

        public IEnumerable<Registration> Registrations => Entries.Select(e => e.Registration);

        public InputContext Context
        {
            get
            {
                var state = InputContext.Always;
                foreach (var (_, reported) in Entries)
                {
                    if (reported is { } value)
                    {
                        state &= value;
                    }
                }

                return state;
            }
        }
    }

    private sealed class Token(Action dispose) : IDisposable
    {
        private Action? _dispose = dispose;

        public void Dispose() => System.Threading.Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }

    private sealed class ObservedCatalog(IInputActionCatalog inner, Action registered) : IInputActionCatalog
    {
        public IReadOnlyList<InputActionInfo> All => inner.All;

        public InputActionInfo? Find(InputAction action) => inner.Find(action);

        public void Register(InputActionInfo info)
        {
            inner.Register(info);
            registered();
        }

        public bool Unregister(string id)
        {
            bool removed = inner.Unregister(id);
            if (removed)
            {
                registered();
            }

            return removed;
        }
    }

    private readonly IInputActionCatalog _catalog;
    private readonly IKeymapStore _store;
    private readonly IInputSuppressionProbe _probe;
    private readonly Action<string>? _log;
    private readonly InputKeymap _keymap;
    private readonly GamepadInputProcessor _pad = new();
    private readonly List<Registration> _registrations = [];
    private readonly ObservedCatalog _observedCatalog;
    private long _sequence;

    public InputService(IInputActionCatalog catalog, IKeymapStore store, IInputSuppressionProbe? probe = null, Action<string>? log = null)
    {
        _catalog = catalog;
        _store = store;
        _probe = probe ?? NoInputSuppressionProbe.Instance;
        _log = log;
        _keymap = new InputKeymap(catalog, store.Load());
        _keymap.Changed += (_, _) => BindingsChanged?.Invoke(this, EventArgs.Empty);
        _observedCatalog = new ObservedCatalog(catalog, OnCatalogRegistered);
        if (_keymap.Rekeyed)
        {
            Save();
        }
    }

    public event EventHandler<InputActionEventArgs>? ActionTriggered;

    public event EventHandler? BindingsChanged;

    public event EventHandler? GamepadActivity;

    public event EventHandler? GamepadEnabledChanged;

    private bool _gamepadEnabled;

    public bool GamepadEnabled
    {
        get => _gamepadEnabled;
        set
        {
            if (_gamepadEnabled == value)
            {
                return;
            }

            _gamepadEnabled = value;
            GamepadEnabledChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public IInputActionCatalog Actions => _observedCatalog;

    public InputTuning Tuning => _keymap.Config.Tuning;

    internal KeymapConfig Config => _keymap.Config;

    public bool ProcessKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var topLevel = e.Source is Visual visual ? TopLevel.GetTopLevel(visual) : null;
        bool claimed = ProcessKey(e.Key, e.KeyModifiers, _probe.GetActive(topLevel));
        if (claimed)
        {
            e.Handled = true;
        }

        return claimed;
    }

    public bool ProcessPointerWheel(PointerWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (SuppressesPointer(e.Source))
        {
            return false;
        }

        bool claimed = ProcessWheel(e.Delta, e.KeyModifiers, visual => e.GetPosition(visual));
        if (claimed)
        {
            e.Handled = true;
        }

        return claimed;
    }

    public bool ProcessPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (SuppressesPointer(e.Source))
        {
            return false;
        }

        var button = e.GetCurrentPoint(null).Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed => MouseButton.Left,
            PointerUpdateKind.MiddleButtonPressed => MouseButton.Middle,
            PointerUpdateKind.RightButtonPressed => MouseButton.Right,
            PointerUpdateKind.XButton1Pressed => MouseButton.XButton1,
            PointerUpdateKind.XButton2Pressed => MouseButton.XButton2,
            _ => MouseButton.None,
        };

        if (button == MouseButton.None)
        {
            return false;
        }

        bool claimed = ProcessMouseButton(button, e.KeyModifiers, e.ClickCount, visual => e.GetPosition(visual));
        if (claimed)
        {
            e.Handled = true;
        }

        return claimed;
    }

    private bool SuppressesPointer(object? source) =>
        _probe.GetActive(source is Visual visual ? TopLevel.GetTopLevel(visual) : null) == InputSuppression.All;

    public bool ProcessKey(Key key, KeyModifiers modifiers) => ProcessKey(key, modifiers, null);

    internal bool ProcessKey(Key key, KeyModifiers modifiers, InputSuppression? suppression)
    {
        if (DeliverBinding(InputBinding.ForKey(key, modifiers), InputDevice.Keyboard, suppression, 1, default, modifiers, null, default))
        {
            return true;
        }

        return modifiers == KeyModifiers.None && suppression != InputSuppression.All && !UiNavigation.IsSending && IsUnboundCanonicalKey(key, suppression);
    }

    private bool IsUnboundCanonicalKey(Key key, InputSuppression? suppression)
    {
        foreach (var info in _catalog.All)
        {
            if (info.CanonicalKey != key || (suppression == InputSuppression.TextEntry && !info.FiresInTextInput))
            {
                continue;
            }

            if (!GetBindings(info.Action).Contains(InputBinding.ForKey(key)))
            {
                return true;
            }
        }

        return false;
    }

    internal bool ProcessWheel(Vector delta, KeyModifiers modifiers, Func<Visual, Point>? position)
    {
        if (Math.Abs(delta.X) >= Tuning.SwipeThreshold)
        {
            var direction = delta.X < 0 ? WheelDirection.Left : WheelDirection.Right;
            if (DeliverBinding(InputBinding.ForWheel(direction, modifiers), InputDevice.Mouse, null, 1, delta, modifiers, position, default))
            {
                return true;
            }
        }

        if (delta.Y != 0)
        {
            var direction = delta.Y > 0 ? WheelDirection.Up : WheelDirection.Down;
            return DeliverBinding(InputBinding.ForWheel(direction, modifiers), InputDevice.Mouse, null, 1, delta, modifiers, position, default);
        }

        return false;
    }

    internal bool ProcessMouseButton(MouseButton button, KeyModifiers modifiers, int clicks, Func<Visual, Point>? position) =>
        DeliverBinding(InputBinding.ForMouseButton(button, modifiers, clicks), InputDevice.Mouse, null, 1, default, modifiers, position, default);

    public bool ProcessGamepad(GamepadState state, TimeSpan elapsed)
    {
        if (state.HasInput(Tuning))
        {
            GamepadActivity?.Invoke(this, EventArgs.Empty);
        }

        bool claimed = false;
        foreach (var signal in _pad.Update(state, elapsed, Tuning))
        {
            if (_padCapture is { } capture)
            {
                if (!GamepadInputs.IsAxis(signal.Input))
                {
                    capture(signal.Input);
                }

                claimed = true;
                continue;
            }

            claimed |= DeliverBinding(InputBinding.ForPad(signal.Input), InputDevice.Gamepad, null, signal.Value, default, KeyModifiers.None, null, elapsed);
        }

        return claimed;
    }

    public void ResetGamepad() => _pad.Reset();

    private Action<GamepadInput>? _padCapture;

    public IDisposable BeginGamepadCapture(Action<GamepadInput> onInput)
    {
        ArgumentNullException.ThrowIfNull(onInput);
        _padCapture = onInput;
        return new Token(() =>
        {
            if (ReferenceEquals(_padCapture, onInput))
            {
                _padCapture = null;
            }
        });
    }

    public bool Dispatch(InputAction action, InputPayload payload = default) =>
        Deliver([action], default, InputDevice.Programmatic, null, payload.Value ?? 1, payload.WheelDelta, payload.Modifiers, payload.PositionResolver, default);

    public IDisposable Register(InputScope scope, Action<InputActionEventArgs> handler, Func<InputContext>? context = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var registration = new Registration(scope, handler, context, ++_sequence);
        _registrations.Add(registration);
        return new Token(() => _registrations.Remove(registration));
    }

    public IReadOnlyList<InputBinding> GetBindings(InputAction action) => _keymap.GetBindings(action);

    public void SetBindings(InputAction action, IReadOnlyList<InputBinding> bindings)
    {
        _keymap.Set(action, bindings);
        Save();
    }

    public void ResetBindings(InputAction action)
    {
        _keymap.Reset(action);
        Save();
    }

    public void ResetAll()
    {
        _keymap.ResetAll();
        Save();
    }

    public IReadOnlyList<InputConflict> FindConflicts(InputAction action, InputBinding binding) => _keymap.FindConflicts(action, binding);

    public bool IsCustomised(InputAction action) => _keymap.IsCustomised(action);

    internal void SaveConfig()
    {
        _keymap.Rebuild();
        Save();
        BindingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnCatalogRegistered()
    {
        if (_keymap.Rebuild())
        {
            Save();
        }

        BindingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Save()
    {
        try
        {
            _store.Save(_keymap.Config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Invoke($"keymap.json could not be saved: {ex.Message}");
        }
    }

    private List<ActiveScope> GetActiveScopes()
    {
        var active = _registrations
            .Select(r => (Registration: r, Context: r.Context?.Invoke()))
            .Where(e => e.Context != InputContext.None)
            .GroupBy(e => e.Registration.Scope.Name)
            .Select(g => new ActiveScope(g.First().Registration.Scope, g.OrderByDescending(e => e.Registration.Sequence).ToList()))
            .ToList();

        if (!active.Any(s => s.Scope.IsGlobal))
        {
            active.Add(new ActiveScope(InputScope.Global, []));
        }

        var topModal = active.Where(s => s.Scope.IsModal).OrderByDescending(s => s.Scope.Priority).FirstOrDefault();
        if (topModal is not null)
        {
            active.RemoveAll(s => !s.Scope.IsGlobal && s != topModal);
        }

        active.Sort((a, b) =>
        {
            int byPriority = b.Scope.Priority.CompareTo(a.Scope.Priority);
            return byPriority != 0 ? byPriority : NewestSequence(b).CompareTo(NewestSequence(a));
        });
        return active;

        static long NewestSequence(ActiveScope scope) => scope.Entries.Count > 0 ? scope.Entries[0].Registration.Sequence : -1;
    }

    private bool DeliverBinding(
        InputBinding binding,
        InputDevice device,
        InputSuppression? suppression,
        double value,
        Vector wheelDelta,
        KeyModifiers modifiers,
        Func<Visual, Point>? position,
        TimeSpan elapsed) =>
        Deliver(_keymap.Resolve(binding), binding, device, suppression, value, wheelDelta, modifiers, position, elapsed);

    private bool Deliver(
        IReadOnlyList<InputAction> candidates,
        InputBinding binding,
        InputDevice device,
        InputSuppression? suppression,
        double value,
        Vector wheelDelta,
        KeyModifiers modifiers,
        Func<Visual, Point>? position,
        TimeSpan elapsed)
    {
        if (candidates.Count == 0 || suppression == InputSuppression.All)
        {
            return false;
        }

        var scopes = GetActiveScopes();
        var eligible = new List<(InputActionInfo Info, ActiveScope Scope)>();
        foreach (var action in candidates)
        {
            if (_catalog.Find(action) is not { } info)
            {
                continue;
            }

            if (suppression == InputSuppression.TextEntry && !info.FiresInTextInput)
            {
                continue;
            }

            if (device == InputDevice.Keyboard && info.CanonicalKey is { } canonical && binding.Kind == InputBindingKind.Key && binding.Key == canonical && binding.Modifiers == KeyModifiers.None)
            {
                continue;
            }

            var scope = scopes.FirstOrDefault(s => s.Scope.Name == info.Scope.Name);
            if (scope is null || !scope.Context.Overlaps(info.Context))
            {
                continue;
            }

            eligible.Add((info, scope));
        }

        if (eligible.Count == 0)
        {
            return false;
        }

        eligible = eligible.OrderByDescending(e => e.Scope.Scope.Priority).ToList();

        InputActionEventArgs? first = null;
        foreach (var (info, scope) in eligible)
        {
            var args = new InputActionEventArgs(info.Action, device, value, wheelDelta, modifiers, position, elapsed, binding);
            first ??= args;
            try
            {
                var handlers = info.Scope.IsGlobal
                    ? scopes.SelectMany(s => s.Registrations).ToList()
                    : scope.Registrations;
                foreach (var registration in handlers)
                {
                    registration.Handler(args);
                    if (args.Handled)
                    {
                        break;
                    }
                }

                if (args.Handled)
                {
                    ActionTriggered?.Invoke(this, args);
                    return true;
                }
            }
            finally
            {
                args.Complete();
            }
        }

        ActionTriggered?.Invoke(this, first!);
        return false;
    }
}
