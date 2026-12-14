using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.Home;
using Paperbunkr.App.Views.Home;

namespace Paperbunkr.App.Views;

public partial class HomeScreen : UserControl
{
    private HomeScreenViewModel? _viewModel;
    private bool _firstReadyEffectsStarted;
    private readonly FocusReclaimer _focus;
    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public HomeScreen()
    {
        InitializeComponent();

        LayoutHost.Contract = HomeLayoutContract.Instance;
        LayoutHost.CreateSlot = HomeLayoutContract.CreateSlot;
        LayoutHost.GetBinding = name => HomeLayoutContract.GetBinding(_viewModel, name);
        LayoutHost.GetCommand = name => HomeLayoutContract.GetCommand(_viewModel, name);
        LayoutHost.ApplyMotion = Theming.Motion.ThemeMotionRuntime.Play;
        LayoutHost.LayoutApplied += () => _focus?.ReclaimIfFocusWithinOrNowhere();

        _focus = new FocusReclaimer(this, () => _viewModel is { Sections.Count: > 0 }, FocusDefault);
        KeyDown += OnHomeKeyDown;
        AddHandler(PointerMovedEvent, OnPointerMovedForMap, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        _screenInput = ScreenInput.Attach(this, InputScope.Home, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.FocusSearch] = () => ScreenInput.FocusTextBox(this, "HomeSearchBox"),
            [InputActionIds.Refresh] = () => _viewModel is { } vm && vm.RefreshCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.RefreshCommand.Execute(null)),
            [InputActionIds.TabNext] = () => _viewModel is { HasPicks: true } vm && ScreenInput.Deferred(() => vm.NextPickCommand.Execute(null)),
            [InputActionIds.TabPrevious] = () => _viewModel is { HasPicks: true } vm && ScreenInput.Deferred(() => vm.PreviousPickCommand.Execute(null)),
            [InputActionIds.HomeCommandBox] = () => _viewModel is { } vm && ScreenInput.Deferred(() => vm.OpenCommandBoxCommand.Execute(null)),
            [InputActionIds.HomeNotToday] = () => _viewModel is { SelectedPick: not null } vm && ScreenInput.Deferred(() => vm.SkipPickCommand.Execute(null)),
            [InputActionIds.HomeOpenDetails] = () => _viewModel is { SelectedPick: not null } vm && ScreenInput.Deferred(() => vm.OpenPickDetailsCommand.Execute(null)),
            [InputActionIds.HomeCustomize] = () => _viewModel is { } vm && ScreenInput.Deferred(() => vm.OpenCustomizeCommand.Execute(null)),
            [InputActionIds.HomeHelp] = () => _viewModel is { } vm && ScreenInput.Deferred(() => vm.OpenHelpCommand.Execute(null)),
            [InputActionIds.CloseCurrentView] = CloseTopLayer,
        });

        DataContextChanged += (_, _) =>
        {
            SubscribeToContentResets(_viewModel, subscribe: false);
            _viewModel = DataContext as HomeScreenViewModel;
            SubscribeToContentResets(_viewModel, subscribe: true);
            ContextMenuHost.SetProvider(this, _viewModel is null ? null : new HomeContextMenuProvider(_viewModel));
            LayoutHost.RefreshBindings();
            TryStartFirstReadyEffects();
        };
        AttachedToVisualTree += (_, _) =>
        {
            TryStartFirstReadyEffects();
            _focus.Reclaim();
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && this.IsAttachedToVisualTree() && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    private bool CloseTopLayer()
    {
        if (_viewModel is { IsCustomizeOpen: true } customize)
        {
            customize.CloseCustomizeCommand.Execute(null);
            return true;
        }

        if (_viewModel is { IsHelpOpen: true } help)
        {
            help.CloseHelpCommand.Execute(null);
            return true;
        }

        return false;
    }

    private void SubscribeToContentResets(HomeScreenViewModel? vm, bool subscribe)
    {
        if (vm is null)
        {
            return;
        }

        foreach (INotifyCollectionChanged collection in new INotifyCollectionChanged[]
                 { vm.Sections, vm.ContinueReading, vm.ArrivalDays, vm.BecauseYouRead, vm.Collections, vm.Picks })
        {
            if (subscribe)
            {
                collection.CollectionChanged += OnContentChanged;
            }
            else
            {
                collection.CollectionChanged -= OnContentChanged;
            }
        }
    }

    private void OnContentChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _focus.ReclaimIfFocusWithinOrNowhere();
        LayoutHost.RefreshBindings();
    }

    private void OnPointerMovedForMap(object? sender, PointerEventArgs e)
    {
        if (_viewModel is not { IsCustomizeOpen: true } vm)
        {
            return;
        }

        string? key = null;
        for (Visual? v = e.Source as Visual; v is not null; v = v.GetVisualParent())
        {
            if (v is Border { Tag: string tag } border && border.Classes.Contains("customizeRow"))
            {
                key = tag;
                break;
            }
        }

        vm.Customize.Highlight(key);
    }

    private void OnHomeKeyDown(object? sender, KeyEventArgs e)
    {
        e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
    }

    private IEnumerable<Visual> SectionDescendants() =>
        this.GetVisualDescendants()
            .OfType<Avalonia.Controls.Presenters.ContentPresenter>()
            .Where(p => p.Content is HomeSectionViewModel)
            .SelectMany(p => p.GetVisualDescendants());

    private void FocusDefault()
    {
        var sections = SectionDescendants().ToList();
        var target = sections.OfType<Button>()
            .FirstOrDefault(b => b.Classes.Contains("comic") && b.Classes.Contains("open") && b.IsEffectivelyEnabled && b.IsEffectivelyVisible) as Control
            ?? sections.OfType<Control>()
            .FirstOrDefault(c => c is Button or Border { Focusable: true } && c.Focusable && c.IsEffectivelyEnabled && c.IsEffectivelyVisible);
        if (target is not null)
        {
            target.Focus(NavigationMethod.Directional);
        }
        else
        {
            FocusReclaimer.FocusFirstButton(this);
        }
    }

    private void TryStartFirstReadyEffects()
    {
        if (_firstReadyEffectsStarted || _viewModel is null || !this.IsAttachedToVisualTree())
        {
            return;
        }

        _firstReadyEffectsStarted = true;
        _viewModel.PlayEntranceAnimation = true;
    }
}
