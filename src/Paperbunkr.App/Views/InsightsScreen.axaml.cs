using System;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class InsightsScreen : UserControl
{
    private const double LabelHiddenBelow = 1180;

    private InsightsScreenViewModel? _subscribed;

    private readonly FocusReclaimer _focus;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public InsightsScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Insights, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.Refresh] = () => DataContext is InsightsScreenViewModel vm && ScreenInput.Deferred(vm.Refresh),
            [InputActionIds.InsightsToday] = () => Run(vm => vm.SelectTodayTabCommand.Execute(null)),
            [InputActionIds.InsightsTrends] = () => Run(vm => vm.SelectTrendsTabCommand.Execute(null)),
            [InputActionIds.InsightsHistory] = () => Run(vm => vm.SelectHistoryTabCommand.Execute(null)),
            [InputActionIds.InsightsRecap] = () => DataContext is InsightsScreenViewModel { IsRecapAvailable: true } && Run(vm => vm.SelectRecapTabCommand.Execute(null)),
            [InputActionIds.InsightsPreviousSection] = () => StepSection(-1),
            [InputActionIds.InsightsNextSection] = () => StepSection(1),
            [InputActionIds.InsightsAddGoal] = () => Run(vm => vm.AddGoalCommand.Execute(null)),
            [InputActionIds.InsightsSearchHistory] = SearchHistory,
            [InputActionIds.FocusSearch] = SearchHistory,
            [InputActionIds.InsightsCommandBox] = () => Run(vm => vm.OpenCommandBoxCommand.Execute(null)),
            [InputActionIds.CloseCurrentView] = () => DataContext is InsightsScreenViewModel vm && vm.CloseTopLayer(),
        });
        _focus = new FocusReclaimer(this, () => DataContext is InsightsScreenViewModel,
            () => FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("tab") && b.Classes.Contains("active")));
        KeyDown += OnScreenKeyDown;
        DataContextChanged += (_, _) => Rebind();
        AttachedToVisualTree += (_, _) => _focus.Reclaim();
        SizeChanged += (_, e) => CommandBoxLabel.IsVisible = e.NewSize.Width >= LabelHiddenBelow;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    private void OnScreenKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is InsightsScreenViewModel vm)
        {
            if (e.Key == Key.Escape && vm.CloseTopLayer())
            {
                e.Handled = true;
                return;
            }

            if (vm.IsStoryOpen && e.Key is Key.Left or Key.Right)
            {
                (e.Key == Key.Left ? vm.StoryBackCommand : vm.StoryNextCommand).Execute(null);
                e.Handled = true;
                return;
            }
        }

        e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
    }

    private bool Run(Action<InsightsScreenViewModel> action)
    {
        if (DataContext is not InsightsScreenViewModel vm)
        {
            return false;
        }

        return ScreenInput.Deferred(() => action(vm));
    }

    private bool StepSection(int step) => DataContext is InsightsScreenViewModel { IsTrendsTabSelected: true } vm
        && ScreenInput.Deferred(() => vm.Stats.SelectedTrendsGroup = (TrendsGroup)(((int)vm.Stats.SelectedTrendsGroup + step + 3) % 3));

    private bool SearchHistory() => Run(vm =>
    {
        vm.SelectHistoryTabCommand.Execute(null);
        Dispatcher.UIThread.Post(() => HistorySearchBox.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
    });

    private void Rebind()
    {
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribed = DataContext as InsightsScreenViewModel;
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(InsightsScreenViewModel.IsTodayTabSelected):
            case nameof(InsightsScreenViewModel.IsTrendsTabSelected):
            case nameof(InsightsScreenViewModel.IsHistoryTabSelected):
            case nameof(InsightsScreenViewModel.IsRecapTabSelected):
                _focus.ReclaimIfFocusLost();
                break;
            case nameof(InsightsScreenViewModel.IsDayDrawerOpen):
                if (_subscribed!.IsDayDrawerOpen)
                {
                    Dispatcher.UIThread.Post(() => DrawerClose.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
                }
                else
                {
                    Dispatcher.UIThread.Post(_focus.ReclaimIfFocusLost, DispatcherPriority.Background);
                }

                break;
            case nameof(InsightsScreenViewModel.IsStoryOpen):
                if (_subscribed!.IsStoryOpen)
                {
                    Dispatcher.UIThread.Post(() => StoryNextButton.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
                }
                else
                {
                    Dispatcher.UIThread.Post(_focus.ReclaimIfFocusLost, DispatcherPriority.Background);
                }

                break;
        }
    }
}
