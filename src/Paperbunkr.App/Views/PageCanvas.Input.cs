using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Paperbunkr.App.Services.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public partial class PageCanvas
{
    public static readonly StyledProperty<IInputService?> InputServiceProperty =
        AvaloniaProperty.Register<PageCanvas, IInputService?>(nameof(InputService));

    public static readonly StyledProperty<bool> ReadingOrderTurnsEnabledProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(ReadingOrderTurnsEnabled));

    private AttachedInputRegistration? _inputRegistration;

    public IInputService? InputService
    {
        get => GetValue(InputServiceProperty);
        set => SetValue(InputServiceProperty, value);
    }

    public bool ReadingOrderTurnsEnabled
    {
        get => GetValue(ReadingOrderTurnsEnabledProperty);
        set => SetValue(ReadingOrderTurnsEnabledProperty, value);
    }

    public Func<bool>? IsInputSuspended { get; set; }

    private static void RegisterInputProperties() =>
        InputServiceProperty.Changed.AddClassHandler<PageCanvas>((canvas, _) => canvas.RefreshInputService());

    private void InitializeInput() =>
        _inputRegistration = new AttachedInputRegistration(
            this, InputScope.Reader, OnInputAction, GetInputContext, InputService ?? InputServiceLocator.Current, () => this.FindAncestorOfType<UserControl>() ?? (Visual)this);

    private void RefreshInputService()
    {
        if (_inputRegistration is { } registration)
        {
            registration.Service = InputService ?? InputServiceLocator.Current;
        }
    }

    private InputContext GetInputContext()
    {
        if (IsInputSuspended?.Invoke() == true)
        {
            return InputContext.None;
        }

        if (IsContinuous)
        {
            return InputContext.Continuous;
        }

        return Page is not null && CanPan() ? InputContext.PagedZoomed : InputContext.PagedUnzoomed;
    }

    private void OnInputAction(InputActionEventArgs e)
    {
        if (e.Device == InputDevice.Gamepad && e.Action.Id is not (InputActionIds.PanHorizontal or InputActionIds.PanVertical or InputActionIds.ZoomAxis))
        {
            Services.Reader.ReaderPerfStats.Current.RecordInput("gamepad button");
        }

        switch (e.Action.Id)
        {
            case InputActionIds.ToggleFullscreen:
                e.Handled = TryExecute(FullscreenToggleCommand);
                break;
            case InputActionIds.RotateClockwise:
                e.Handled = TryExecute(RotateClockwiseCommand);
                break;
            case InputActionIds.RotateCounterClockwise:
                e.Handled = TryExecute(RotateCounterClockwiseCommand);
                break;
            case InputActionIds.PreviousBookmark:
                e.Handled = TryExecute(PreviousBookmarkCommand);
                break;
            case InputActionIds.NextBookmark:
                e.Handled = TryExecute(NextBookmarkCommand);
                break;
            case InputActionIds.JumpBack:
                e.Handled = TryExecute(JumpBackCommand);
                break;
            case InputActionIds.ReportBadPage:
                e.Handled = TryExecute(ReportBadPageCommand);
                break;
            case InputActionIds.CommandPalette:
                e.Handled = TryExecute(CommandPaletteCommand);
                break;
            case InputActionIds.GoToPage:
                e.Handled = TryExecute(GoToPageCommand);
                break;
            case InputActionIds.ToggleSessionHud:
                e.Handled = TryExecute(ToggleSessionHudCommand);
                break;
            case InputActionIds.ToggleWarmShift:
                e.Handled = TryExecute(ToggleWarmShiftCommand);
                break;
            case InputActionIds.CopyPage:
                e.Handled = TryExecute(CopyPageCommand);
                break;
            case InputActionIds.NextProfile:
                e.Handled = TryExecute(NextProfileCommand);
                break;
            case InputActionIds.ToggleGuidedView:
                e.Handled = TryExecute(ToggleGuidedViewCommand);
                break;
            case InputActionIds.ToggleAutoScroll:
                e.Handled = TryExecute(ToggleAutoScrollCommand);
                break;

            case InputActionIds.ZoomIn:
            case InputActionIds.ZoomOut:
                e.Handled = HandleZoomAction(e);
                break;
            case InputActionIds.FitOriginal:
                e.Handled = TryExecuteFit(ImageFitMode.Original);
                break;
            case InputActionIds.FitAll:
                e.Handled = TryExecuteFit(ImageFitMode.Fit);
                break;
            case InputActionIds.FitWidth:
                e.Handled = TryExecuteFit(ImageFitMode.FitWidth);
                break;
            case InputActionIds.FitHeight:
                e.Handled = TryExecuteFit(ImageFitMode.FitHeight);
                break;
            case InputActionIds.FitBest:
                e.Handled = TryExecuteFit(ImageFitMode.BestFit);
                break;

            case InputActionIds.NextPage:
                e.Handled = HandleReadingOrderTurn(e, forward: true);
                break;
            case InputActionIds.PreviousPage:
                e.Handled = HandleReadingOrderTurn(e, forward: false);
                break;
            case InputActionIds.ScrollPageDown:
                e.Handled = HandleScrollPage(e, forward: true);
                break;
            case InputActionIds.ScrollPageUp:
                e.Handled = HandleScrollPage(e, forward: false);
                break;

            case InputActionIds.PageTurnLeft:
                e.Handled = !PadIgnoresHorizontalTurn(e) && ExecuteTurn(forward: false);
                break;
            case InputActionIds.PageTurnRight:
                e.Handled = !PadIgnoresHorizontalTurn(e) && ExecuteTurn(forward: true);
                break;

            case InputActionIds.PageTurnUp:
                e.Handled = IsPagedVertical && ExecuteTurn(forward: false);
                break;
            case InputActionIds.PageTurnDown:
                e.Handled = IsPagedVertical && ExecuteTurn(forward: true);
                break;

            case InputActionIds.PanLeft:
                e.Handled = HandleZoomedArrow(dx: -1, dy: 0);
                break;
            case InputActionIds.PanRight:
                e.Handled = HandleZoomedArrow(dx: 1, dy: 0);
                break;
            case InputActionIds.PanUp:
                e.Handled = HandleZoomedArrow(dx: 0, dy: -1);
                break;
            case InputActionIds.PanDown:
                e.Handled = HandleZoomedArrow(dx: 0, dy: 1);
                break;

            case InputActionIds.ScrollLeft:
                e.Handled = HandleContinuousArrow(e, dx: -1, dy: 0);
                break;
            case InputActionIds.ScrollRight:
                e.Handled = HandleContinuousArrow(e, dx: 1, dy: 0);
                break;
            case InputActionIds.ScrollUp:
                e.Handled = HandleContinuousArrow(e, dx: 0, dy: -1);
                break;
            case InputActionIds.ScrollDown:
                e.Handled = HandleContinuousArrow(e, dx: 0, dy: 1);
                break;
            case InputActionIds.ScrollToStart:
                ScrollOffset = 0;
                e.Handled = true;
                break;
            case InputActionIds.ScrollToEnd:
                ScrollOffset = ClampScrollOffset(double.MaxValue);
                e.Handled = true;
                break;

            case InputActionIds.PanHorizontal:
                GamepadAnalog(e.Value, 0, e.Elapsed);
                e.Handled = true;
                break;
            case InputActionIds.PanVertical:
                GamepadAnalog(0, e.Value, e.Elapsed);
                e.Handled = true;
                break;
            case InputActionIds.ZoomAxis:
                GamepadZoom(e.Value, e.Elapsed);
                e.Handled = true;
                break;
        }
    }

    private bool HandleZoomAction(InputActionEventArgs e)
    {
        if (e.Device == InputDevice.Mouse && e.WheelDelta.Y != 0)
        {
            SmoothZoomBy(ZoomPanMath.WheelZoomFactor(e.WheelDelta.Y, WheelZoomStep), e.GetPosition(this));
            return true;
        }

        return TryExecute(e.Action.Id == InputActionIds.ZoomIn ? ZoomInCommand : ZoomOutCommand);
    }

    private bool TryExecuteFit(ImageFitMode mode)
    {
        if (SetFitModeCommand?.CanExecute(mode) != true)
        {
            return false;
        }

        SetFitModeCommand.Execute(mode);
        return true;
    }

    private bool HandleReadingOrderTurn(InputActionEventArgs e, bool forward)
    {
        if (!ReadingOrderTurnsEnabled || !MouseButtonAllowed(e))
        {
            return false;
        }

        NoteDeviceInput(e);
        return ExecuteReadingOrderTurn(forward);
    }

    private bool HandleScrollPage(InputActionEventArgs e, bool forward)
    {
        if (!MouseButtonAllowed(e))
        {
            return false;
        }

        NoteDeviceInput(e);
        double screen = (ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Height : Bounds.Width) * PageJumpFraction;
        ScrollOffset = ClampScrollOffset(ScrollOffset + (forward ? screen : -screen));
        return true;
    }

    private bool MouseButtonAllowed(InputActionEventArgs e) => e.Device != InputDevice.Mouse || ExtraMouseButtonsTurnPages;

    private bool PadIgnoresHorizontalTurn(InputActionEventArgs e) => e.Device == InputDevice.Gamepad && IsPagedVertical;

    private static void NoteDeviceInput(InputActionEventArgs e)
    {
        var binding = e.Binding;
        if (binding.Kind == InputBindingKind.Key && binding.Key is Key.MediaNextTrack or Key.MediaPreviousTrack or Key.MediaPlayPause or Key.MediaStop)
        {
            Services.Reader.ReaderPerfStats.Current.RecordInput($"media key {binding.Key}");
        }
        else if (binding.Kind == InputBindingKind.MouseButton && binding.Button is MouseButton.XButton1 or MouseButton.XButton2)
        {
            Services.Reader.ReaderPerfStats.Current.RecordInput(binding.Button == MouseButton.XButton2 ? "mouse side button 2 (forward)" : "mouse side button 1 (back)");
        }
    }

    private bool HandleZoomedArrow(int dx, int dy)
    {
        if (Page is null)
        {
            return false;
        }

        if (!GuidedSteps)
        {
            PanOrTurnFromKey(-dx * KeyPanStep, -dy * KeyPanStep);
            return true;
        }

        if (dx == 0 && ExecuteReadingOrderTurn(forward: dy > 0))
        {
            return true;
        }

        if (dx == 0)
        {
            return IsPagedVertical && ExecuteTurn(forward: dy > 0);
        }

        return ExecuteTurn(forward: dx > 0);
    }

    private bool HandleContinuousArrow(InputActionEventArgs e, int dx, int dy)
    {
        if (e.Device == InputDevice.Gamepad)
        {
            ApplyContinuousMove(dx, dy, WheelScrollStepPixels, KeyPanStep);
            return true;
        }

        bool vertical = ContinuousAxis == ReaderLayoutModel.Axis.Vertical;
        int along = vertical ? dy : dx;
        if (along == 0)
        {
            return false;
        }

        ScrollOffset = ClampScrollOffset(ScrollOffset + (along * WheelScrollStepPixels));
        return true;
    }
}
