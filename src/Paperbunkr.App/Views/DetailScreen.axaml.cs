using Avalonia.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Views;

public partial class DetailScreen : UserControl
{
    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public DetailScreen()
    {
        InitializeComponent();
        var handlers = DetailScreenSupport.TabKeys(() => TabsView.FindControl<Control>("InlineStrip"));
        handlers[InputActionIds.TabNext] = () => TabStrip.Step(TabsView, 1);
        handlers[InputActionIds.TabPrevious] = () => TabStrip.Step(TabsView, -1);
        handlers[InputActionIds.DetailBack] = () => Model is { } vm && vm.GoBackCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.GoBackCommand.Execute(null));
        handlers[InputActionIds.DetailContinue] = () => Model is { } vm && vm.ContinueCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.ContinueCommand.Execute(null));
        handlers[InputActionIds.DetailEdit] = () => Model is { } vm && vm.EditCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.EditCommand.Execute(null));
        handlers[InputActionIds.DetailRead] = () => PickedCard is { } card && Model is { } vm && ScreenInput.Deferred(() => vm.Tabs.OpenIssue(card));
        handlers[InputActionIds.DetailToggleRead] = () => PickedCard is { } card && Model is { IsRemoteSeries: false } vm && ScreenInput.Deferred(() =>
        {
            if (card.IsRead)
            {
                vm.Tabs.MarkIssueUnreadCommand.Execute(card);
            }
            else
            {
                vm.Tabs.MarkIssueReadCommand.Execute(card);
            }
        });
        handlers[InputActionIds.DetailSelect] = () => DetailScreenSupport.FocusedContext<IssueCardSample>(this) is { } card && Model is { } vm
            && ScreenInput.Deferred(() => vm.Tabs.ToggleIssueSelection(card, isShiftHeld: false));
        handlers[InputActionIds.DetailNextView] = () => Model is { Tabs.IsIssuesTab: true } vm && ScreenInput.Deferred(() => vm.Tabs.IssueViewMode =
            (Paperbunkr.Data.Entities.DetailIssueViewMode)(((int)vm.Tabs.IssueViewMode + 1) % 3));
        _screenInput = ScreenInput.Attach(this, InputScope.Detail, handlers);
        DetailCosmetics.Attach(this);
        DetailScreenSupport.AttachStuckBar(Scroller, StuckBar, () => TabsView.FindControl<Control>("InlineStrip"));
        Header.MoreEntries = MoreEntries;
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += (_, _) => Scroller.Offset = default;
    }

    private DetailScreenViewModel? Model => DataContext as DetailScreenViewModel;

    private IssueCardSample? PickedCard =>
        DetailScreenSupport.FocusedContext<IssueCardSample>(this) ?? Model?.Tabs.FirstSelectedCard
        ?? Model?.Tabs.Issues.FirstOrDefault(c => c.IsNextUp);

    private IReadOnlyList<ContextMenuEntry>? MoreEntries()
    {
        if (Model is not { } vm)
        {
            return null;
        }

        var entries = new List<ContextMenuEntry>();
        if (!vm.IsRemoteSeries && vm.CurrentSeriesId is int seriesId)
        {
            entries.Add(ContextMenuEntry.Item("Mark all read", new RelayCommand(() => vm.MarkSeries(seriesId, true))));
            entries.Add(ContextMenuEntry.Item("Mark all unread", new RelayCommand(() => vm.MarkSeries(seriesId, false))));
            entries.Add(ContextMenuEntry.Separator);
            entries.Add(ContextMenuEntry.Item("Change series cover…", vm.ChangeSeriesCoverCommand));
        }

        if (vm.Tabs.Issues.FirstOrDefault(c => c.HasFile) is { } first)
        {
            entries.Add(ContextMenuEntry.Item("Show in Explorer", vm.Tabs.RevealIssueCommand, first));
        }

        entries.Add(ContextMenuEntry.Item("Find relations", new RelayCommand(() =>
        {
            vm.Tabs.GoRelatedCommand.Execute(null);
            if (vm.Tabs.FindRelationsCommand.CanExecute(null))
            {
                vm.Tabs.FindRelationsCommand.Execute(null);
            }
        })));
        entries.Add(ContextMenuEntry.Item("Find missing issues", new RelayCommand(() =>
        {
            vm.Tabs.GoIssuesCommand.Execute(null);
            Avalonia.Threading.Dispatcher.UIThread.Post(Scroller.ScrollToEnd, Avalonia.Threading.DispatcherPriority.Background);
        })));
        return entries;
    }
}
