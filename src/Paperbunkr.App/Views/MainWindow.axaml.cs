using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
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

    private readonly DispatcherTimer _railCollapseTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };

    private readonly FocusReclaimer _sidebarFocus;

    private bool _sidebarHadFocus;
    private int _sidebarLastRowIndex;

    private readonly IInputService _input;

    private readonly InputHost _inputHost;
    private readonly IDisposable _globalInput;
    private readonly AppGamepadHost _gamepadHost;

    public MainWindow()
    {
        InitializeComponent();

        _sidebarFocus = new FocusReclaimer(ContextualSidebar, () => DataContext is MainViewModel { ShowContextualSidebar: true }, FocusSidebarRow);
        AddHandler(GotFocusEvent, OnAnyGotFocus);
        foreach (var name in new[]
                 {
                     "LibraryCollections", "BuiltInSmartLists", "CustomSmartLists", "MaintenanceSmartLists",
                     "SeriesSmartLists", "NovelSmartLists", "PluginSmartLists", "ContinuityList", "StoryEvents",
                 })
        {
            if (this.FindControl<ItemsControl>(name) is { } list)
            {
                WatchSidebarList(list);
            }
        }

        SharedElementTransitionService.Shared.RegisterOverlayHost(TransitionOverlay);

        DataContextChanged += OnDataContextChanged;
        _railCollapseTimer.Tick += OnRailCollapseTimerTick;

        _taskbarBadgeTimer.Tick += (_, _) => RefreshTaskbarBadge();
        _taskbarBadgeTimer.Start();
        Opened += (_, _) => RefreshTaskbarBadge();
        Activated += (_, _) => RefreshTaskbarBadge();
        _trayIconService.RestoreRequested += RestoreFromTray;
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
        ContextualSidebar.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Enter or Key.Space && e.Source is Button { Classes: var rowClasses } && rowClasses.Contains("sideItemButton"))
            {
                _sidebarKeyActivated = true;
            }
        }, RoutingStrategies.Tunnel);
        ContextualSidebar.AddHandler(Button.ClickEvent, OnSidebarClick, RoutingStrategies.Bubble, handledEventsToo: true);
        ContextualSidebar.AddHandler(KeyUpEvent, (_, _) => Dispatcher.UIThread.Post(() => _sidebarKeyActivated = false, DispatcherPriority.Background), RoutingStrategies.Bubble, handledEventsToo: true);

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
        if (e.Property == WindowStateProperty)
        {
            SharedElementTransitionService.Shared.Cancel();
        }

        if (e.Property == WindowStateProperty && WindowState == WindowState.Minimized && IsMinimizeToTrayEnabled())
        {
            MinimizeToTray();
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
                        && !NavRail.IsVisualAncestorOf(c) && !ContextualSidebar.IsVisualAncestorOf(c))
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
                    if (ContextualSidebar.Bounds.Width > 0 && ContextualSidebar.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("sideItemButton") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled) is { } side)
                    {
                        side.Focus(NavigationMethod.Directional);
                    }
                    else
                    {
                        EnterScreen();
                    }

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

    private bool _sidebarKeyActivated;

    private void EnterScreen()
    {
        if (DataContext is MainViewModel { IsEvents: true } && this.GetVisualDescendants().OfType<ContinuityScreen>().FirstOrDefault(s => s.IsEffectivelyVisible) is { } continuity)
        {
            continuity.FocusEntry();
            return;
        }

        FirstScreenControl()?.Focus(NavigationMethod.Directional);
    }

    private void OnSidebarClick(object? sender, RoutedEventArgs e)
    {
        if (!_sidebarKeyActivated)
        {
            return;
        }

        _sidebarKeyActivated = false;
        if (DataContext is MainViewModel { IsEvents: true })
        {
            Dispatcher.UIThread.Post(EnterScreen, DispatcherPriority.Background);
        }
    }

    private void OnSidebarKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.None && e.Source is Button { Classes: var sideClasses } && sideClasses.Contains("sideItemButton"))
        {
            if (e.Key == Key.Right)
            {
                EnterScreen();
                e.Handled = true;
                return;
            }
        }

        GridNavigationDirection? direction = e.Key switch
        {
            Key.Up => GridNavigationDirection.Up,
            Key.Down => GridNavigationDirection.Down,
            Key.Home => GridNavigationDirection.Home,
            Key.End => GridNavigationDirection.End,
            _ => null,
        };

        if (direction is null || sender is not Border sidebarBorder ||
            e.Source is not Button { Classes: var classes } focusedButton || !classes.Contains("sideItemButton"))
        {
            return;
        }

        if (sidebarBorder.Bounds.Width <= 0)
        {
            return;
        }

        var rows = sidebarBorder.GetVisualDescendants()
            .OfType<Button>()
            .Where(b => b.Classes.Contains("sideItemButton") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled)
            .Select(b => new GridKeyboardNavigation.GridItem<Button>(b, BoundsRelativeTo(b, sidebarBorder)))
            .ToList();

        if (rows.Count == 0)
        {
            return;
        }

        GridKeyboardNavigation.Navigate(rows, focusedButton, direction.Value).Focus();
        e.Handled = true;
    }

    private System.Collections.Generic.List<Button> SidebarRows() =>
        ContextualSidebar.GetVisualDescendants().OfType<Button>()
            .Where(b => b.Classes.Contains("sideItemButton") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Focusable)
            .ToList();

    private void OnAnyGotFocus(object? sender, RoutedEventArgs e)
    {
        var inSidebar = e.Source is Visual v && v.GetSelfAndVisualAncestors().Any(a => ReferenceEquals(a, ContextualSidebar));
        _sidebarHadFocus = inSidebar;
        if (inSidebar && e.Source is Button button && SidebarRows().IndexOf(button) is var index and >= 0)
        {
            _sidebarLastRowIndex = index;
        }
    }

    private void FocusSidebarRow()
    {
        var rows = SidebarRows();
        if (rows.Count > 0)
        {
            rows[Math.Min(_sidebarLastRowIndex, rows.Count - 1)].Focus(NavigationMethod.Directional);
        }
    }

    private void WatchSidebarList(ItemsControl list)
    {
        System.Collections.Specialized.INotifyCollectionChanged? current = null;
        void OnChanged(object? s, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (_sidebarHadFocus)
            {
                _sidebarFocus.ReclaimIfFocusLost();
            }
        }

        void Attach()
        {
            if (current is not null)
            {
                current.CollectionChanged -= OnChanged;
            }

            current = list.ItemsSource as System.Collections.Specialized.INotifyCollectionChanged;
            if (current is not null)
            {
                current.CollectionChanged += OnChanged;
            }
        }

        list.PropertyChanged += (_, e) =>
        {
            if (e.Property == ItemsControl.ItemsSourceProperty)
            {
                Attach();
                OnChanged(list, null!);
            }
        };
        Attach();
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

        viewModel.ActivityCenter.Alerts.CollectionChanged += (_, _) => Dispatcher.UIThread.Post(() => RefreshTaskbarBadge(), DispatcherPriority.Background);

        if (_toastPresenter is null)
        {
            _toastPresenter = new ToastPresenter(this.FindControl<Panel>("ToastStack")!);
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
            bool persistent = request.Actions is not null;
            if (persistent)
            {
                _persistentToasts[request] = view;
            }

            _toastPresenter.Show(view, expiration: persistent ? System.TimeSpan.Zero : System.TimeSpan.FromSeconds(5));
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
