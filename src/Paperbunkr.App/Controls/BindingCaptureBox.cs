using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Controls;

public sealed class BindingCaptureBox : Border, IInputSuppressor
{
    public static readonly StyledProperty<ICommand?> CaptureCommandProperty =
        AvaloniaProperty.Register<BindingCaptureBox, ICommand?>(nameof(CaptureCommand));

    public static readonly StyledProperty<ICommand?> CancelCommandProperty =
        AvaloniaProperty.Register<BindingCaptureBox, ICommand?>(nameof(CancelCommand));

    static BindingCaptureBox()
    {
        FocusableProperty.OverrideDefaultValue<BindingCaptureBox>(true);

        BackgroundProperty.OverrideDefaultValue<BindingCaptureBox>(Avalonia.Media.Brushes.Transparent);
    }

    private readonly TextBlock _prompt;
    private IDisposable? _padCapture;

    public IInputService? InputService { get; set; }

    public BindingCaptureBox()
    {
        _prompt = new TextBlock
        {
            FontSize = 12,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        };
        Child = _prompt;
        UpdatePrompt();

        LostFocus += (_, _) => Cancel();
    }

    public ICommand? CaptureCommand
    {
        get => GetValue(CaptureCommandProperty);
        set => SetValue(CaptureCommandProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    public InputSuppression Suppression => InputSuppression.All;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
        {
            if (change.GetNewValue<bool>())
            {
                Dispatcher.UIThread.Post(() => Focus());
                StartListeningToController();
            }
            else
            {
                StopListeningToController();
            }
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopListeningToController();
        base.OnDetachedFromVisualTree(e);
    }

    private void StartListeningToController()
    {
        StopListeningToController();
        UpdatePrompt();
        var input = InputService ?? InputServiceLocator.Current;
        _padCapture = input.BeginGamepadCapture(pad =>
            Dispatcher.UIThread.Post(() => Capture(InputBinding.ForPad(pad))));
    }

    private void StopListeningToController()
    {
        _padCapture?.Dispose();
        _padCapture = null;
    }

    private void UpdatePrompt() =>
        _prompt.Text = (InputService ?? InputServiceLocator.Current).GamepadEnabled
            ? "Press a key, a mouse button or a controller button, or turn the wheel…  (Esc cancels)"
            : "Press a key, a mouse button, or turn the wheel…  (Esc cancels). To use a controller button, turn on 'Use a game controller' first.";

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        if (IsModifierKey(e.Key))
        {
            return;
        }

        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            Cancel();
            return;
        }

        Capture(InputBinding.ForKey(e.Key, e.KeyModifiers));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var button = e.GetCurrentPoint(this).Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.MiddleButtonPressed => MouseButton.Middle,
            PointerUpdateKind.XButton1Pressed => MouseButton.XButton1,
            PointerUpdateKind.XButton2Pressed => MouseButton.XButton2,
            _ => MouseButton.None,
        };

        if (button == MouseButton.None)
        {
            return;
        }

        e.Handled = true;

        Capture(InputBinding.ForMouseButton(button, e.KeyModifiers, clicks: 1));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.Delta.X == 0 && e.Delta.Y == 0)
        {
            return;
        }

        var direction = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y)
            ? (e.Delta.X < 0 ? WheelDirection.Left : WheelDirection.Right)
            : (e.Delta.Y > 0 ? WheelDirection.Up : WheelDirection.Down);
        e.Handled = true;
        Capture(InputBinding.ForWheel(direction, e.KeyModifiers));
    }

    private void Capture(InputBinding binding)
    {
        if (CaptureCommand is { } command && command.CanExecute(binding))
        {
            command.Execute(binding);
        }
    }

    private void Cancel()
    {
        if (CancelCommand is { } command && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;
}
