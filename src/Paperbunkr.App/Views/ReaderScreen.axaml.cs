using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public partial class ReaderScreen : UserControl
{
    private ReaderScreenViewModel? _viewModel;
    private Window? _hostWindow;
    private readonly AttachedInputRegistration _readerInput;
    private readonly AttachedInputRegistration _overlayInput;

    private DispatcherTimer? _gamepadSupervisor;

    public ReaderScreen()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        InitializePinPanel();

        PageCanvasControl.PropertyChanged += (_, e) =>
        {
            if (e.Property == PageCanvas.PanOffsetXProperty || e.Property == PageCanvas.PanOffsetYProperty
                || e.Property == PageCanvas.ScrollOffsetProperty || e.Property == PageCanvas.ReadingModeProperty)
            {
                Backdrop.ParallaxSource = ParallaxSourceFor(PageCanvasControl);
            }
        };
        ClipOverlay.RegionCaptured += OnClipRegionCaptured;

        PageDotsItemsControl.AddHandler(PointerMovedEvent, OnPageDotsPointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        PageDotsItemsControl.AddHandler(PointerExitedEvent, OnPageDotsPointerExited, RoutingStrategies.Bubble, handledEventsToo: true);

        _readerInput = new AttachedInputRegistration(
            this, InputScope.Reader, OnReaderInputAction, () => _viewModel?.IsKeyboardOverlayOpen == true ? InputContext.None : InputContext.Always, focusRoot: () => this);
        _overlayInput = new AttachedInputRegistration(
            this, InputScope.Reader, OnOverlayInputAction, () => _viewModel?.IsKeyboardOverlayOpen == true ? InputContext.Always : InputContext.None, focusRoot: () => this);
        PageCanvasControl.IsInputSuspended = () => _viewModel?.IsKeyboardOverlayOpen == true;

        AddHandler(KeyDownEvent, OnEndCardKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);

        AddHandler(KeyDownEvent, OnReportPickerKeyDown, RoutingStrategies.Tunnel);

        AddHandler(KeyDownEvent, (_, _) => _viewModel?.NoteReaderInput(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => _viewModel?.NoteReaderInput(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, (_, _) => _viewModel?.NoteReaderInput(), RoutingStrategies.Tunnel, handledEventsToo: true);

        AddHandler(KeyDownEvent, OnPaletteKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _hostWindow = TopLevel.GetTopLevel(this) as Window;
        if (_hostWindow is not null)
        {
            _hostWindow.PropertyChanged += OnHostWindowPropertyChanged;
        }

        UpdatePresence();
        _gamepadSupervisor ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _gamepadSupervisor.Tick -= OnGamepadSupervisorTick;
        _gamepadSupervisor.Tick += OnGamepadSupervisorTick;
        _gamepadSupervisor.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _gamepadSupervisor?.Stop();
        if (_hostWindow is not null)
        {
            _hostWindow.PropertyChanged -= OnHostWindowPropertyChanged;
            _hostWindow = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void OnGamepadSupervisorTick(object? sender, EventArgs e) => UpdatePresence();

    private void OnHostWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.IsActiveProperty)
        {
            UpdatePresence();
        }
    }

    private void UpdatePresence()
    {
        bool present = IsEffectivelyVisible && _hostWindow is { IsActive: true };
        _viewModel?.SetUserPresent(present);
    }

    private void OnGamepadActivity(object? sender, EventArgs e)
    {
        if (IsEffectivelyVisible)
        {
            _viewModel?.NoteReaderInput();
        }
    }

    private void OnReaderInputAction(InputActionEventArgs e)
    {
        if (_viewModel is not { } vm)
        {
            return;
        }

        switch (e.Action.Id)
        {
            case InputActionIds.ToggleInfoPanel:
                e.Handled = Run(vm.ToggleInfoPanelCommand);
                break;
            case InputActionIds.PinPage:
                e.Handled = Run(vm.PinCurrentPageCommand);
                break;
            case InputActionIds.ClipRegion:
                e.Handled = Run(vm.ToggleClipModeCommand);
                break;
            case InputActionIds.TogglePerfOverlay:
                e.Handled = Run(vm.TogglePerfOverlayCommand);
                break;
            case InputActionIds.LeaveReader:
                e.Handled = Run(vm.GoBackCommand);
                break;
            case InputActionIds.ToggleChrome:
                e.Handled = Run(vm.ToggleChromeCommand);
                break;
            case InputActionIds.ResetZoom:
                e.Handled = Run(vm.ResetZoomCommand);
                break;
            case InputActionIds.ToggleDoublePageMode:
                e.Handled = Run(vm.ToggleDoublePageModeCommand);
                break;
            case InputActionIds.ToggleReadingDirection:
                e.Handled = Run(vm.ToggleReadingModeCommand);
                break;
            case InputActionIds.FirstPage:
                e.Handled = vm.GoToFirstPage();
                break;
            case InputActionIds.LastPage:
                e.Handled = vm.GoToLastPage();
                break;
        }
    }

    private static bool Run(System.Windows.Input.ICommand? command)
    {
        if (command?.CanExecute(null) != true)
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    private void OnOverlayInputAction(InputActionEventArgs e)
    {
        if (e.Device != InputDevice.Gamepad || _viewModel is not { } vm)
        {
            return;
        }

        var palette = vm.Palette;
        string id = e.Action.Id;
        if (id == InputActionIds.CommandPalette)
        {
            palette.Toggle();
            e.Handled = true;
            return;
        }

        bool up = id is InputActionIds.PageTurnUp or InputActionIds.PanUp or InputActionIds.ScrollUp;
        bool down = id is InputActionIds.PageTurnDown or InputActionIds.PanDown or InputActionIds.ScrollDown;
        bool accept = id is InputActionIds.NextPage or InputActionIds.ScrollPageDown;
        bool cancel = id is InputActionIds.PreviousPage or InputActionIds.ScrollPageUp;
        if (palette.IsOpen)
        {
            if (up)
            {
                palette.MoveSelection(-1);
            }
            else if (down)
            {
                palette.MoveSelection(1);
            }
            else if (accept)
            {
                palette.ExecuteSelectedCommand.Execute(null);
            }
            else if (cancel)
            {
                palette.Close();
            }
        }
        else if (vm.IsReportPickerOpen && cancel)
        {
            vm.CancelReportPickerCommand.Execute(null);
        }

        e.Handled = true;
    }

    private void OnPaletteKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is not { Palette: { IsOpen: true } palette } vm)
        {
            return;
        }

        var pressed = InputBinding.ForKey(e.Key, e.KeyModifiers);
        if (vm.Input.GetBindings(InputActionIds.CommandPalette).Contains(pressed) || vm.Input.GetBindings(InputActionIds.GoToPage).Contains(pressed))
        {
            palette.Close();
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                palette.Close();
                e.Handled = true;
                break;
            case Key.Down:
                palette.MoveSelection(1);
                e.Handled = true;
                break;
            case Key.Up:
                palette.MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                palette.ExecuteSelectedCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnPalettePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ReaderCommandPaletteViewModel.IsOpen) || sender is not ReaderCommandPaletteViewModel palette)
        {
            return;
        }

        if (palette.IsOpen)
        {
            Dispatcher.UIThread.Post(() =>
            {
                PaletteQueryBox.Focus();
                PaletteQueryBox.SelectAll();
            });
        }
        else
        {
            Dispatcher.UIThread.Post(() => PageCanvasControl.Focus());
        }
    }

    private void OnReportPickerKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is not { IsReportPickerOpen: true })
        {
            return;
        }

        PageReportReason? reason = e.Key switch
        {
            Key.D1 or Key.NumPad1 => PageReportReason.Corrupt,
            Key.D2 or Key.NumPad2 => PageReportReason.Blank,
            Key.D3 or Key.NumPad3 => PageReportReason.LowRes,
            Key.D4 or Key.NumPad4 => PageReportReason.Other,
            _ => null,
        };

        if (reason is { } chosen)
        {
            _viewModel.ReportPageReasonCommand.Execute(chosen);
        }
        else if (e.Key == Key.Escape)
        {
            _viewModel.CancelReportPickerCommand.Execute(null);
        }

        e.Handled = true;
    }

    private void OnEndCardKeyDown(object? sender, KeyEventArgs e) => _viewModel?.CancelEndCardCountdown();

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.ScrollToPageRequested -= OnScrollToPageRequested;
            _viewModel.NoteFocusRequested -= OnNoteFocusRequested;
            _viewModel.ZoomStepRequested -= OnZoomStepRequested;
            _viewModel.ZoomResetRequested -= OnZoomResetRequested;
            _viewModel.CurrentPageIndexChanged -= OnCurrentPageIndexChanged;
            _viewModel.ReflowTransitionRequested -= OnReflowTransitionRequested;
            _viewModel.Palette.PropertyChanged -= OnPalettePropertyChanged;
            _viewModel.Input.GamepadActivity -= OnGamepadActivity;
        }

        _viewModel = DataContext as ReaderScreenViewModel;

        var input = _viewModel?.Input ?? NullInputService.Instance;
        _readerInput.Service = input;
        _overlayInput.Service = input;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.ScrollToPageRequested += OnScrollToPageRequested;
            _viewModel.NoteFocusRequested += OnNoteFocusRequested;
            _viewModel.ZoomStepRequested += OnZoomStepRequested;
            _viewModel.ZoomResetRequested += OnZoomResetRequested;
            _viewModel.CurrentPageIndexChanged += OnCurrentPageIndexChanged;
            _viewModel.ReflowTransitionRequested += OnReflowTransitionRequested;
            _viewModel.Input.GamepadActivity += OnGamepadActivity;
            _viewModel.Palette.PropertyChanged += OnPalettePropertyChanged;
        }

        UpdatePresence();
    }

    private void OnScrollToPageRequested(int pageIndex) => PageCanvasControl.ScrollToPage(pageIndex);

    private void OnClipRegionCaptured(object? sender, Rect e)
    {
        var imageBounds = PageCanvasControl.GetCurrentImageBounds();
        if (_viewModel is null || imageBounds.Width <= 0 || imageBounds.Height <= 0)
        {
            return;
        }

        double x = Math.Clamp((e.X - imageBounds.X) / imageBounds.Width, 0, 1);
        double y = Math.Clamp((e.Y - imageBounds.Y) / imageBounds.Height, 0, 1);
        double width = Math.Clamp(e.Width / imageBounds.Width, 0, 1 - x);
        double height = Math.Clamp(e.Height / imageBounds.Height, 0, 1 - y);
        _viewModel.CaptureClip(new Rect(x, y, width, height));
    }

    private void OnNoteFocusRequested() => Dispatcher.UIThread.Post(() =>
    {
        NoteBox.Focus();
        NoteBox.CaretIndex = NoteBox.Text?.Length ?? 0;
    });

    private void OnClipCaptionLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: NoteListItem item } box)
        {
            _viewModel?.CommitClipCaption(item, box.Text);
        }
    }

    private readonly TranslateTransform _pinDrag = new();
    private bool _pinDragging;
    private Point _pinDragStart;

    private void InitializePinPanel()
    {
        PinPanel.RenderTransform = _pinDrag;
        PinPanel.PointerPressed += OnPinPressed;
        PinPanel.PointerMoved += OnPinMoved;
        PinPanel.PointerReleased += OnPinReleased;
        PinPanel.PointerCaptureLost += (_, _) => EndPinDrag();
        PinPanel.PointerWheelChanged += OnPinWheel;
    }

    private void OnPinPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(PinPanel).Properties.IsLeftButtonPressed || (e.Source is Visual source && source.FindAncestorOfType<Button>() is not null))
        {
            return;
        }

        _pinDragging = true;
        _pinDragStart = e.GetPosition(this);
        e.Pointer.Capture(PinPanel);
        e.Handled = true;
    }

    private void OnPinMoved(object? sender, PointerEventArgs e)
    {
        if (!_pinDragging)
        {
            return;
        }

        var point = e.GetPosition(this);
        _pinDrag.X = point.X - _pinDragStart.X;
        _pinDrag.Y = point.Y - _pinDragStart.Y;
        e.Handled = true;
    }

    private void OnPinReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_pinDragging)
        {
            return;
        }

        var point = e.GetPosition(this);
        e.Pointer.Capture(null);
        EndPinDrag();
        _viewModel?.SetPinCorner(Services.Reader.ReaderPinMath.NearestCorner(point, Bounds.Size));
        e.Handled = true;
    }

    private void EndPinDrag()
    {
        _pinDragging = false;
        _pinDrag.X = 0;
        _pinDrag.Y = 0;
    }

    private void OnPinWheel(object? sender, PointerWheelEventArgs e)
    {
        if (e.Delta.Y != 0)
        {
            _viewModel?.StepPinSize(e.Delta.Y > 0);
            e.Handled = true;
        }
    }

    private void OnZoomStepRequested(double factor) => PageCanvasControl.SmoothZoomBy(factor);

    private void OnZoomResetRequested() => PageCanvasControl.SmoothZoomToFit();

    private void OnReflowTransitionRequested(Bitmap? oldPrimary, Bitmap? oldSecondary, bool oldIsRightToLeft) =>
        PageCanvasControl.PlayReflowTransition(oldPrimary, oldSecondary, oldIsRightToLeft);

    private void OnCurrentPageIndexChanged(int pageIndex)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (ThumbnailsItemsControl.ContainerFromIndex(pageIndex) is Control container)
            {
                container.BringIntoView();
            }
        });
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReaderScreenViewModel.ShowChrome) && _viewModel is { ShowChrome: false }
            && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
            && focused.GetSelfAndVisualAncestors().OfType<Border>().Any(b => b.Classes.Contains("chromeCluster")))
        {
            PageCanvasControl.Focus();
        }

        if (e.PropertyName == nameof(ReaderScreenViewModel.CurrentPage))
        {
            Dispatcher.UIThread.Post(() => PageCanvasControl.Focus());
            return;
        }

        if (e.PropertyName == nameof(ReaderScreenViewModel.IsPanelFlashVisible) && _viewModel is { IsPanelFlashVisible: true } flashVm)
        {
            PanelFlashOverlay.PageRect = PageCanvasControl.GetPageScreenRect();
            PanelFlashOverlay.Panels = PageCanvasControl.GetShownPanels();
            PanelFlashOverlay.Confident = flashVm.CurrentPagePanels?.Confident ?? false;
            return;
        }

        if (e.PropertyName == nameof(ReaderScreenViewModel.IsReportPickerOpen) && _viewModel is { IsReportPickerOpen: false })
        {
            Dispatcher.UIThread.Post(() => PageCanvasControl.Focus());
            return;
        }

        if (e.PropertyName == nameof(ReaderScreenViewModel.IsFullscreen) && _viewModel is not null)
        {
            ApplyFullscreenState(_viewModel.IsFullscreen);

            Dispatcher.UIThread.Post(() => PageCanvasControl.Focus());
        }
    }

    private void ApplyFullscreenState(bool isFullscreen)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
        {
            window.WindowState = isFullscreen ? WindowState.FullScreen : WindowState.Normal;
        }
    }

    private const double NavigateZoneWidth = 300, NavigateZoneHeight = 60;
    private const double ActionsZoneWidth = 220, ActionsZoneHeight = 60;
    private const double ViewZoneWidth = 300, ViewZoneHeight = 80;
    private const double PageTurnZoneWidth = 520, PageTurnZoneHeight = 70;

    private void OnReaderPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_viewModel is null || sender is not Visual rootVisual)
        {
            return;
        }

        _viewModel.NotePointerActivity();
        if (_viewModel.ChromeHoverMode == ReaderChromeHoverMode.Ambient)
        {
            _viewModel.NotifyCursorActivity();
            return;
        }

        Point pos = e.GetPosition(rootVisual);
        Size bounds = ((Control)rootVisual).Bounds.Size;

        _viewModel.IsNavigateClusterHovered = pos.X < NavigateZoneWidth && pos.Y < NavigateZoneHeight;
        _viewModel.IsActionsClusterHovered = pos.X > bounds.Width - ActionsZoneWidth && pos.Y < ActionsZoneHeight;
        _viewModel.IsViewClusterHovered = pos.X < ViewZoneWidth && pos.Y > bounds.Height - ViewZoneHeight;
        Point? contextStripOrigin = ContextStrip.TranslatePoint(new Point(0, 0), rootVisual);
        _viewModel.IsContextStripHovered = _viewModel.HasContextStrip
            && contextStripOrigin is { } origin
            && new Rect(origin, ContextStrip.Bounds.Size).Contains(pos);
        double pageTurnCenter = bounds.Width / 2;
        _viewModel.IsPageTurnClusterHovered = pos.Y > bounds.Height - PageTurnZoneHeight
            && pos.X > pageTurnCenter - (PageTurnZoneWidth / 2) && pos.X < pageTurnCenter + (PageTurnZoneWidth / 2);

        _viewModel.RefreshShortcutHints();
    }

    private void OnReaderSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.IsViewClusterCollapsed = e.NewSize.Width < 720;
            _viewModel.NotifyCanvasResized((int)e.NewSize.Width, (int)e.NewSize.Height);
        }
    }

    private void OnThumbnailPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Border { DataContext: ReaderThumbnailSample thumbnail } && DataContext is ReaderScreenViewModel viewModel)
        {
            viewModel.SelectThumbnailCommand.Execute(thumbnail);
        }
    }

    private const double MagnifyRadius = 34.0;
    private const double MagnifyMaxScale = 2.2;

    private void OnPageDotsPointerMoved(object? sender, PointerEventArgs e)
    {
        double pointerX = e.GetPosition(PageDotsItemsControl).X;
        foreach (var dot in PageDotsItemsControl.GetVisualDescendants().OfType<Button>())
        {
            if (!dot.Classes.Contains("pageDot"))
            {
                continue;
            }

            Point? center = dot.TranslatePoint(new Point(dot.Bounds.Width / 2, dot.Bounds.Height / 2), PageDotsItemsControl);
            double distance = center is { } c ? Math.Abs(pointerX - c.X) : double.MaxValue;
            double t = Math.Clamp(1.0 - distance / MagnifyRadius, 0.0, 1.0);
            double scale = 1.0 + (MagnifyMaxScale - 1.0) * (t * t);
            dot.RenderTransform = new ScaleTransform(scale, scale);
        }
    }

    private void OnPageDotsPointerExited(object? sender, PointerEventArgs e)
    {
        foreach (var dot in PageDotsItemsControl.GetVisualDescendants().OfType<Button>())
        {
            if (dot.Classes.Contains("pageDot"))
            {
                dot.RenderTransform = null;
            }
        }
    }

    internal static Vector ParallaxSourceFor(PageCanvas canvas) => canvas.ReadingMode switch
    {
        ReadingMode.VerticalContinuous or ReadingMode.Webtoon => new Vector(canvas.PanOffsetX, canvas.PanOffsetY + canvas.ScrollOffset),
        ReadingMode.HorizontalContinuous => new Vector(canvas.PanOffsetX + canvas.ScrollOffset, canvas.PanOffsetY),
        ReadingMode.HorizontalContinuousRightToLeft => new Vector(canvas.PanOffsetX - canvas.ScrollOffset, canvas.PanOffsetY),
        _ => new Vector(canvas.PanOffsetX, canvas.PanOffsetY),
    };
}
