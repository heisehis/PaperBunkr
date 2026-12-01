using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;
using System.Collections.Generic;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

public partial class PreferencesScreen : UserControl
{
    private PreferencesScreenViewModel? _vm;
    private DispatcherTimer? _pulseTimer;
    private Control? _pulsing;

    private readonly FocusReclaimer _focus;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public PreferencesScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Preferences, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.FocusSearch] = () => ScreenInput.FocusTextBox(this, "ShortcutSearchBox") || ScreenInput.FocusTextBox(this, "PreferencesSearchBox"),

            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
        });
        _focus = new FocusReclaimer(this, () => DataContext is PreferencesScreenViewModel, FocusFallback);
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += OnDataContextChanged;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focus.Reclaim();
    }

    private void FocusFallback()
    {
        if (_vm?.IsSearching == true)
        {
            if (this.FindControl<ItemsControl>("SearchResultsList") is { } results)
            {
                FocusReclaimer.FocusFirstButton(results);
            }

            return;
        }

        FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("prefNavItem") && b.Classes.Contains("active"));
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null)
        {
            _vm.ScrollToAnchorRequested -= OnScrollToAnchorRequested;
            _vm.PropertyChanged -= OnVmPropertyChanged;
        }

        _vm = DataContext as PreferencesScreenViewModel;

        if (_vm is not null)
        {
            _vm.ScrollToAnchorRequested += OnScrollToAnchorRequested;
            _vm.PropertyChanged += OnVmPropertyChanged;
        }
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PreferencesScreenViewModel.ActiveSection) or nameof(PreferencesScreenViewModel.IsSearching))
        {
            _focus.ReclaimIfFocusWithinOrNowhere();
        }
    }

    private void OnScrollToAnchorRequested(string anchorKey)
    {
        Dispatcher.UIThread.Post(
            () => Dispatcher.UIThread.Post(() => ScrollToAnchor(anchorKey), DispatcherPriority.Background),
            DispatcherPriority.Background);
    }

    private void ScrollToAnchor(string anchorKey)
    {
        var host = this.FindControl<Panel>("ContentHost");
        if (host is null)
        {
            return;
        }

        var target = host.GetVisualDescendants()
            .OfType<Control>()
            .FirstOrDefault(c => c.Tag as string == anchorKey);

        if (target is null)
        {
            return;
        }

        target.BringIntoView();

        if (target is Border border && Paperbunkr.App.Theming.Motion.MotionPolicy.AllowsMotion(Paperbunkr.App.Theming.Motion.MotionRole.Reveal))
        {
            Pulse(border);
        }
    }

    private void Pulse(Control target)
    {
        _pulseTimer?.Stop();
        _pulsing?.Classes.Remove("searchPulse");

        _pulsing = target;
        target.Classes.Add("searchPulse");

        _pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _pulseTimer.Tick += (_, _) =>
        {
            _pulseTimer?.Stop();
            _pulsing?.Classes.Remove("searchPulse");
            _pulsing = null;
        };
        _pulseTimer.Start();
    }
}
