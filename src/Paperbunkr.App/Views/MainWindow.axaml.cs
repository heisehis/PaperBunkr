using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media.Transformation;
using Avalonia.LogicalTree;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Theming;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class MainWindow : Window
{
    private ToastPresenter? _toastPresenter;

    private readonly Dictionary<ToastRequest, Control> _persistentToasts = new();

    private readonly TrayIconService _trayIconService = new();
    private TaskbarBadgeService? _taskbarBadge;
    private readonly DispatcherTimer _taskbarBadgeTimer = new() { Interval = TimeSpan.FromSeconds(30) };

    private bool _allowRealClose;

    private readonly IDisposable _personalityClasses;

    private readonly DispatcherTimer _railCollapseTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };

    private readonly IInputService _input;

    private readonly InputHost _inputHost;
    private readonly IDisposable _globalInput;
    private readonly AppGamepadHost _gamepadHost;

    public MainWindow()
    {
        InitializeComponent();
        _personalityClasses = PersonalityClassSync.Attach(this);
        ApplyTitleBar(UiSettingsStore.Current.ThemedTitleBar);
        UiSettingsStore.Changed += OnUiSettingsChanged;
        TitleStrip.PointerPressed += OnTitleStripPointerPressed;

        SharedElementTransitionService.Shared.RegisterOverlayHost(TransitionOverlay);

        DataContextChanged += OnDataContextChanged;
        HookRailIndicator();
        _railCollapseTimer.Tick += OnRailCollapseTimerTick;

        _taskbarBadgeTimer.Tick += (_, _) => RefreshTaskbarBadge();
        _taskbarBadgeTimer.Start();
        Opened += (_, _) => RefreshTaskbarBadge();
        Activated += (_, _) => RefreshTaskbarBadge();
        _trayIconService.RestoreRequested += RestoreFromTray;
        _trayIconService.ContinueRequested += () =>
        {
            RestoreFromTray();
            if (DataContext is not MainViewModel continueViewModel)
            {
                return;
            }

            int? issueId = null;
            try
            {
                using var context = PaperbunkrDb.CreateContext();
                issueId = Paperbunkr.Data.Metadata.HomeFeedResolver.GetContinueReadingMixed(context, 1).FirstOrDefault(c => c.ResumeIssue is not null)?.ResumeIssue?.Id;
            }
            catch
            {
            }

            if (issueId is { } id)
            {
                continueViewModel.OpenReaderForPlugin(id);
            }
        };
        _trayIconService.ScanRequested += () =>
        {
            if (DataContext is MainViewModel scanViewModel)
            {
                scanViewModel.Library.ScanLibraryCommand.Execute(null);
            }
        };
        _trayIconService.ExitRequested += ExitFromTray;
        PropertyChanged += OnWindowPropertyChanged;
        Closing += OnWindowClosing;

        _input = InputServiceLocator.Current;

        AddHandler(KeyDownEvent, (_, e) =>
        {
            OverlayShell.LastInputWasKeyboard = true;
            if (!e.Handled && OverlayShell.TryRedirectKey(this, e.Key, e.KeyModifiers))
            {
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, _) => OverlayShell.LastInputWasKeyboard = false, RoutingStrategies.Tunnel, handledEventsToo: true);

        _inputHost = InputHost.Attach(this, _input);
        _globalInput = _input.Register(InputScope.Global, OnGlobalInputAction);

        AddHandler(KeyDownEvent, OnArrowKeyFallback, RoutingStrategies.Bubble);

        _gamepadHost = new AppGamepadHost(this, _input, new XInputSource());
    }

    private void OnGlobalInputAction(InputActionEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
        {
            return;
        }

        switch (e.Action.Id)
        {
            case InputActionIds.CloseCurrentView:
                viewModel.EscapeCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.NavigateBack when viewModel.IsLibrary && viewModel.Library.CanBrowsePrevious:
                viewModel.Library.BrowsePreviousCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.NavigateForward when viewModel.IsLibrary && viewModel.Library.CanBrowseNext:
                viewModel.Library.BrowseNextCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.NavigateBack when e.Device == InputDevice.Keyboard || viewModel.CanNavigateBack:
                viewModel.NavigateBackCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.NavigateForward when e.Device == InputDevice.Keyboard || viewModel.CanNavigateForward:
                viewModel.NavigateForwardCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.OpenQuickOpen when viewModel.CurrentScreen is not ("reader" or "bookReader" or "pdfReader"):
                viewModel.OpenQuickOpenCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.OpenSettings:
                viewModel.GoPreferencesCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.CycleScreenForward:
                viewModel.CycleScreenForwardCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.CycleScreenBackward:
                viewModel.CycleScreenBackCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.Undo:
                viewModel.UndoCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.Redo:
                viewModel.RedoCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.Quit:
                Close();
                e.Handled = true;
                break;

            case InputActionIds.OpenShortcutSheet:
                viewModel.OpenShortcutSheet();
                e.Handled = true;
                break;

            case InputActionIds.ToggleSidebar:
                viewModel.ToggleNavRailPinCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.TabNext:
                viewModel.CycleScreenForwardCommand.Execute(null);
                e.Handled = true;
                break;

            case InputActionIds.TabPrevious:
                viewModel.CycleScreenBackCommand.Execute(null);
                e.Handled = true;
                break;

            default:
                e.Handled = UiNavigation.TryHandle(this, e);
                break;
        }
    }
    protected override void OnClosed(EventArgs e)
    {
        _gamepadHost?.Dispose();
        _globalInput?.Dispose();
        _inputHost?.Dispose();
        base.OnClosed(e);
    }

    private void OnWindowPropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty)
        {
            ApplyWidthClasses(Bounds.Width);
        }

        if (e.Property == WindowStateProperty)
        {
            SharedElementTransitionService.Shared.Cancel();
        }

        if (e.Property == WindowStateProperty && WindowState == WindowState.Minimized && IsMinimizeToTrayEnabled())
        {
            MinimizeToTray();
        }
    }

    public const double TitleBarHeight = 32;

    private void OnTitleStripPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        BeginMoveDrag(e);
    }

    private void OnUiSettingsChanged(UiSettings settings)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            ApplyTitleBar(settings.ThemedTitleBar);
        }
        else
        {
            Dispatcher.UIThread.Post(() => ApplyTitleBar(settings.ThemedTitleBar));
        }
    }

    private void OnCaptionMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnCaptionMaximize(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCaptionClose(object? sender, RoutedEventArgs e) => Close();

    private void ApplyTitleBar(bool themed)
    {
        WindowDecorations = themed ? Avalonia.Controls.WindowDecorations.BorderOnly : Avalonia.Controls.WindowDecorations.Full;
        ExtendClientAreaToDecorationsHint = themed;
        ExtendClientAreaTitleBarHeightHint = themed ? TitleBarHeight : -1;
        TitleStrip.IsVisible = themed;
    }

    public const double NarrowWidth = 1200;

    public const double TightWidth = 1100;

    private void ApplyWidthClasses(double width)
    {
        Classes.Set("narrow", width < NarrowWidth);
        Classes.Set("tight", width < TightWidth);
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.IsTightWindow = width < TightWidth;
        }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowRealClose || e.CloseReason != WindowCloseReason.WindowClosing)
        {
            return;
        }

        if (IsMinimizeToTrayEnabled())
        {
            e.Cancel = true;
            MinimizeToTray();
            return;
        }

        if (IsConfirmBeforeCloseEnabled() || DataContext is MainViewModel { Reading.Review.HasDraft: true }
            || DataContext is MainViewModel { Reading.Review.IsBusy: true })
        {
            e.Cancel = true;
            _ = ConfirmCloseAndExitAsync();
        }
    }

    private static bool IsConfirmBeforeCloseEnabled()
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.GetOrCreateAppSettings().ConfirmBeforeClose;
    }

    private async Task ConfirmCloseAndExitAsync()
    {
        if (DataContext is MainViewModel reviewVm && !await reviewVm.Reading.Review.ConfirmExitAsync()) return;
        bool confirmed = IsConfirmBeforeCloseEnabled() && DataContext is MainViewModel vm
            ? await vm.Dialogs.ConfirmAsync("Are you sure you wanna go? (｡•́︿•̀｡)", title: "Confirm Close", confirmLabel: "Close", cancelLabel: "Cancel")
            : true;

        if (confirmed)
        {
            _allowRealClose = true;
            Close();
        }
    }

    private void MinimizeToTray()
    {
        _trayIconService.IsVisible = true;

        if (ShowFirstTimeTrayNoticeIfNeeded())
        {
            var hideAfterNotice = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            hideAfterNotice.Tick += (_, _) =>
            {
                hideAfterNotice.Stop();
                Hide();
            };
            hideAfterNotice.Start();
        }
        else
        {
            Hide();
        }
    }

    public void BringToFront()
    {
        if (!IsVisible)
        {
            RestoreFromTray();
        }
        else if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        bool topmost = Topmost;
        Topmost = true;
        Topmost = topmost;
    }

    private void RestoreFromTray()
    {
        _trayIconService.IsVisible = false;
        WindowState = WindowState.Normal;
        Show();
        Activate();
    }

    private async void ExitFromTray()
    {
        if (DataContext is MainViewModel vm && !await vm.Reading.Review.ConfirmExitAsync()) return;
        _allowRealClose = true;
        _trayIconService.IsVisible = false;
        if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
        else
        {
            Close();
        }
    }

    private Rect _railIndicatorRect;

    private void HookRailIndicator()
    {
        foreach (var button in RailDock.GetLogicalDescendants().OfType<Button>().Where(b => b.Classes.Contains("rail")))
        {
            button.Classes.CollectionChanged += (_, _) => Dispatcher.UIThread.Post(UpdateRailIndicator, DispatcherPriority.Render);
        }

        RailDock.LayoutUpdated += (_, _) => UpdateRailIndicator();
    }

    private void UpdateRailIndicator()
    {
        var active = RailDock.GetLogicalDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Classes.Contains("rail") && !b.Classes.Contains("pinToggle") && b.Classes.Contains("active") && b.IsEffectivelyVisible);
        if (active is null || active.Bounds.Width < 1 || active.TranslatePoint(default, RailHost) is not { } origin)
        {
            RailIndicator.IsVisible = false;
            return;
        }

        var rect = new Rect(origin, active.Bounds.Size);
        if (RailIndicator.IsVisible && rect == _railIndicatorRect)
        {
            return;
        }

        _railIndicatorRect = rect;
        RailIndicator.Width = rect.Width;
        RailIndicator.Height = rect.Height;
        RailIndicator.RenderTransform = TransformOperations.Parse(FormattableString.Invariant($"translate({rect.X}px, {rect.Y}px)"));
        RailIndicator.IsVisible = true;
        if (!RailIndicator.Classes.Contains("settled"))
        {
            Dispatcher.UIThread.Post(() => RailIndicator.Classes.Add("settled"), DispatcherPriority.Background);
        }
    }

    private void RailPointerEntered(object? sender, PointerEventArgs e)
    {
        using var context = PaperbunkrDb.CreateContext();
        if (!context.GetOrCreateAppSettings().NavRailHoverExpandEnabled)
        {
            return;
        }

        _railCollapseTimer.Stop();
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.IsNavRailHoverExpanded = true;
        }
    }

    private void RailPointerExited(object? sender, PointerEventArgs e)
    {
        _railCollapseTimer.Stop();
        _railCollapseTimer.Start();
    }

    private Control? FirstScreenControl() =>
        this.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && c.IsTabStop && c is not TextBox && c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c.Bounds.Width > 0
                        && !NavRail.IsVisualAncestorOf(c))
            .Select(c => (Control: c, Origin: c.TranslatePoint(default, this)))
            .Where(x => x.Origin is not null && x.Origin.Value.X > NavRail.Bounds.Right - 1)
            .OrderBy(x => Math.Round(x.Origin!.Value.Y / 8))
            .ThenBy(x => x.Origin!.Value.X)
            .Select(x => x.Control)
            .FirstOrDefault();

    private List<Button> RailButtons() =>
        NavRail.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("rail") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled).ToList();

    private void OnArrowKeyFallback(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
            || e.Source is not Visual source || !NavRail.IsEffectivelyVisible || NavRail.Bounds.Width <= 0)
        {
            return;
        }

        if (OverlayShell.TopmostOpen(this) is not null)
        {
            return;
        }

        var rail = RailButtons();
        if (rail.Count == 0)
        {
            return;
        }

        if (NavRail.IsVisualAncestorOf(source) || ReferenceEquals(source, NavRail))
        {
            if (e.Source is not Button { } focused || !rail.Contains(focused))
            {
                return;
            }

            switch (e.Key)
            {
                case Key.Up or Key.Down or Key.Home or Key.End:
                    var direction = e.Key switch
                    {
                        Key.Up => GridNavigationDirection.Up,
                        Key.Down => GridNavigationDirection.Down,
                        Key.Home => GridNavigationDirection.Home,
                        _ => GridNavigationDirection.End,
                    };
                    var items = rail.Select(b => new GridKeyboardNavigation.GridItem<Button>(b, BoundsRelativeTo(b, NavRail))).ToList();
                    GridKeyboardNavigation.Navigate(items, focused, direction).Focus(NavigationMethod.Directional);
                    e.Handled = true;
                    break;
                case Key.Right:
                    EnterScreen();
                    e.Handled = true;
                    break;
            }

            return;
        }

        if (e.Key == Key.Left && source is not TextBox)
        {
            (rail.FirstOrDefault(b => b.Classes.Contains("active")) ?? rail[0]).Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    private void EnterScreen()
    {
        if (DataContext is MainViewModel { IsEvents: true } && this.GetVisualDescendants().OfType<ContinuityScreen>().FirstOrDefault(s => s.IsEffectivelyVisible) is { } continuity)
        {
            continuity.FocusEntry();
            return;
        }

        FirstScreenControl()?.Focus(NavigationMethod.Directional);
    }

    private static Rect BoundsRelativeTo(Control control, Visual ancestor)
    {
        var origin = control.TranslatePoint(new Point(0, 0), ancestor) ?? default;
        return new Rect(origin, control.Bounds.Size);
    }

    private void OnRailCollapseTimerTick(object? sender, EventArgs e)
    {
        _railCollapseTimer.Stop();
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.IsNavRailHoverExpanded = false;
        }
    }

    public void RefreshTaskbarBadge(bool rerender = false)
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            bool enabled = context.GetOrCreateAppSettings().ShowTaskbarBadge;
            int count = enabled && DataContext is MainViewModel viewModel ? viewModel.ActivityCenter.Alerts.Count : 0;
            _taskbarBadge ??= new TaskbarBadgeService(this);
            _taskbarBadge.Show(count, rerender);
            _trayIconService.SetAccentDot(count > 0, rerender);
        }
        catch
        {
        }
    }

    private static bool IsMinimizeToTrayEnabled()
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.GetOrCreateAppSettings().MinimizeToTray;
    }

    private bool ShowFirstTimeTrayNoticeIfNeeded()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        if (settings.MinimizeToTrayNoticeShown)
        {
            return false;
        }

        settings.MinimizeToTrayNoticeShown = true;
        context.SaveChanges();

        if (DataContext is MainViewModel viewModel)
        {
            viewModel.ShowMinimizeToTrayNotice();
        }

        return true;
    }

    private void OnDataContextChanged(object? sender, System.EventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
        {
            return;
        }

        ApplyWidthClasses(Bounds.Width);
        void RefreshTrayStatus()
        {
            string? title = viewModel.Activity.ActiveJobs.FirstOrDefault(j => !j.IsUpkeep && j.IsRunning)?.Title;
            _trayIconService.UpdateStatus(TrayIconService.ComposeStatus(viewModel.StatusBar.HasActiveJobs, title, viewModel.StatusBar.SingleJobPercentText, viewModel.ActivityCenter.Alerts.Count));
        }

        viewModel.Activity.Changed += (_, _) => Dispatcher.UIThread.Post(RefreshTrayStatus);
        RefreshTrayStatus();

        viewModel.ActivityCenter.Alerts.CollectionChanged += (_, args) =>
        {
            Dispatcher.UIThread.Post(() => RefreshTaskbarBadge(), DispatcherPriority.Background);
            if (args.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add && !IsVisible && UiSettingsStore.Current.NotifyWhenInTray)
            {
                foreach (var added in args.NewItems?.OfType<ActivityAlert>() ?? Enumerable.Empty<ActivityAlert>())
                {
                    if (added.Severity != ActivityAlertSeverity.Info)
                    {
                        TrayToastService.Show(added.Title, added.Detail ?? string.Empty);
                    }
                }
            }
        };

        if (_toastPresenter is null)
        {
            _toastPresenter = new ToastPresenter(this.FindControl<Panel>("ToastStack")!);
            _toastPresenter.MoreRequested += () => viewModel.ActivityCenter.TogglePeekCommand.Execute(null);
            _toastPresenter.Closed += view =>
            {
                foreach (var entry in _persistentToasts)
                {
                    if (ReferenceEquals(entry.Value, view))
                    {
                        _persistentToasts.Remove(entry.Key);
                        break;
                    }
                }
            };
        }

        viewModel.ToastRequested += request =>
        {
            var view = new PbToastView { DataContext = request };
            bool persistent = request.Actions is not null && !request.Expires;
            if (request.Actions is not null)
            {
                _persistentToasts[request] = view;
            }

            _toastPresenter.Show(view, expiration: persistent ? System.TimeSpan.Zero : System.TimeSpan.FromSeconds(request.Expires ? 8 : 5));
        };
        viewModel.ToastCloseRequested += request =>
        {
            if (_persistentToasts.Remove(request, out var view))
            {
                _toastPresenter.Close(view);
            }
        };
    }
}
