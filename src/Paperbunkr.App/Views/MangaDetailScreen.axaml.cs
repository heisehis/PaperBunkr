using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;
using System;
using System.Collections.Generic;
using Paperbunkr.App.Services.Input;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Views;

public partial class MangaDetailScreen : UserControl
{
    private readonly FocusReclaimer _focus;
    private MangaDetailScreenViewModel? _viewModel;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public MangaDetailScreen()
    {
        InitializeComponent();
        var handlers = new Dictionary<string, Func<bool>>(DetailScreenSupport.TabKeys(() => InlineStrip))
        {
            [InputActionIds.TabNext] = () => TabStrip.Step(InlineStrip, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(InlineStrip, -1),
            [InputActionIds.DetailRead] = () => PickedRow is { } row && _viewModel is { } vm && ScreenInput.Deferred(() => vm.OpenChapterCommand.Execute(row)),
            [InputActionIds.DetailToggleRead] = () => PickedRow is { } row && _viewModel is { IsRemoteSeries: false } vm && ScreenInput.Deferred(() =>
                (row.IsRead ? vm.MarkChapterUnreadCommand : vm.MarkChapterReadCommand).Execute(row)),
            [InputActionIds.DetailBack] = () => _viewModel is { } vm && vm.GoBackCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.GoBackCommand.Execute(null)),
            [InputActionIds.DetailContinue] = () => _viewModel is { } vm && vm.ContinueCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.ContinueCommand.Execute(null)),
            [InputActionIds.DetailEdit] = () => _viewModel is { } vm && vm.EditSeriesCommand.CanExecute(null) && ScreenInput.Deferred(() => vm.EditSeriesCommand.Execute(null)),
        };
        _screenInput = ScreenInput.Attach(this, InputScope.Detail, handlers);
        DetailScreenSupport.AttachStuckBar(Scroller, StuckBar, () => InlineStrip);
        Header.MoreEntries = MoreEntries;
        DetailCosmetics.Attach(this);
        ChapterListHeader.ColumnResized += (field, width) => _viewModel?.SetChapterColumnWidth(field, width);
        ChapterListHeader.ColumnMoved += (field, target) => _viewModel?.MoveChapterColumn(field, target);
        _focus = new FocusReclaimer(this, () => _viewModel is not null, FocusDefault);
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += (_, _) => Subscribe();
        AttachedToVisualTree += (_, _) => _focus.Reclaim();
    }

    private ChapterRowSample? PickedRow =>
        DetailScreenSupport.FocusedContext<ChapterRowSample>(this) ?? _viewModel?.Chapters.FirstOrDefault(c => c.IsNextUp);

    private IReadOnlyList<ContextMenuEntry>? MoreEntries()
    {
        if (_viewModel is not { } vm)
        {
            return null;
        }

        var entries = new List<ContextMenuEntry>();
        if (!vm.IsRemoteSeries && vm.CurrentSeriesId is int seriesId)
        {
            entries.Add(ContextMenuEntry.Item("Mark all read", new RelayCommand(() => vm.MarkSeries(seriesId, true))));
            entries.Add(ContextMenuEntry.Item("Mark all unread", new RelayCommand(() => vm.MarkSeries(seriesId, false))));
            entries.Add(ContextMenuEntry.Separator);
            entries.Add(ContextMenuEntry.Item("Edit series…", vm.EditSeriesCommand));
            entries.Add(ContextMenuEntry.Item("Change series cover…", vm.ChangeSeriesCoverCommand));
        }

        if (vm.Chapters.FirstOrDefault() is { } first)
        {
            entries.Add(ContextMenuEntry.Item("Show in Explorer", vm.RevealChapterCommand, first));
        }

        entries.Add(ContextMenuEntry.Item("Find relations", new RelayCommand(() =>
        {
            vm.GoRelatedTabCommand.Execute(null);
            if (vm.Tabs.FindRelationsCommand.CanExecute(null))
            {
                vm.Tabs.FindRelationsCommand.Execute(null);
            }
        })));
        entries.Add(ContextMenuEntry.Item("Check MangaDex for missing chapters", new RelayCommand(() =>
        {
            vm.GoChaptersTabCommand.Execute(null);
            if (vm.MissingChapters.CheckCommand.CanExecute(null))
            {
                vm.MissingChapters.CheckCommand.Execute(null);
            }

            Avalonia.Threading.Dispatcher.UIThread.Post(Scroller.ScrollToEnd, Avalonia.Threading.DispatcherPriority.Background);
        })));
        return entries;
    }

    private void OnChapterGroupClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && _viewModel is { } vm)
        {
            ContextMenuHost.ShowMenu(button, vm.ChapterGroupMenu());
        }
    }

    private void OnColumnsClick(object? sender, RoutedEventArgs e) => _viewModel?.ListLayouts?.ShowListOptionsCommand.Execute(null);

    private void Subscribe()
    {
        if (_viewModel is { } old)
        {
            old.PropertyChanged -= OnViewModelPropertyChanged;
            old.ChapterGroups.CollectionChanged -= OnChaptersChanged;
        }

        _viewModel = DataContext as MangaDetailScreenViewModel;
        if (_viewModel is { } vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            vm.ChapterGroups.CollectionChanged += OnChaptersChanged;
        }
    }

    private void OnChaptersChanged(object? sender, NotifyCollectionChangedEventArgs e) => _focus.ReclaimIfFocusWithinOrNowhere();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MangaDetailScreenViewModel.MangaActiveTab))
        {
            _focus.ReclaimIfFocusLost();
        }
    }

    private void OnChapterKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is Visual row && FocusReclaimer.TryStepVertically(row, e))
        {
            e.Handled = true;
        }
    }

    private void FocusDefault()
    {
        var row = this.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Classes.Contains("chapterRow") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled);
        if (row is not null)
        {
            bool atTop = Scroller.Offset.Y <= 0;
            row.Focus(NavigationMethod.Directional);
            if (atTop)
            {
                Scroller.Offset = default;
            }
            else
            {
                FocusReclaimer.BringIntoViewWithRing(row);
            }
            return;
        }

        FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("tab") && b.Classes.Contains("active"));
    }
}
