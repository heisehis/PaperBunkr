using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class ContinuityScreen : UserControl
{
    private const double KindWidth = 96;

    private readonly FocusReclaimer _focus;
    private readonly AttachedInputRegistration _screenInput;
    private ContinuityScreenViewModel? _vm;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public ContinuityScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Continuity, UnlessCast(new Dictionary<string, Func<bool>>
        {
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.Refresh] = () => _vm is { } vm && ScreenInput.Deferred(() => Refresh(vm)),
            [InputActionIds.ContinuityToggleMapMaximize] = () => _vm?.ToggleMapMaximize() == true,
            [InputActionIds.CloseCurrentView] = BackOut,
            [InputActionIds.NewItem] = () => OpenNew(),
            [InputActionIds.EventsNew] = () => OpenNew(),
            [InputActionIds.EventsAddIssues] = () => _vm is { HasPage: true } vm && ScreenInput.Deferred(() => AddTo(vm)),
            [InputActionIds.EventsShowAll] = () => _vm is { } vm && ScreenInput.Deferred(() => vm.ToggleWallCommand.Execute(null)),
            [InputActionIds.EventsReview] = () => _vm is { } vm && ScreenInput.Deferred(() => vm.ToggleReviewCommand.Execute(null)),
            [InputActionIds.EventsPrevious] = () => _vm is { } vm && ScreenInput.Deferred(() => vm.StepItem(-1)),
            [InputActionIds.EventsNext] = () => _vm is { } vm && ScreenInput.Deferred(() => vm.StepItem(1)),
            [InputActionIds.EventsReadingOrderTab] = () => _vm is { HasPage: true } vm && ScreenInput.Deferred(() => vm.ShowTabCommand.Execute(vm.IsEventSelected ? "order" : "story")),
            [InputActionIds.EventsMapTab] = () => _vm is { HasPage: true } vm && ScreenInput.Deferred(() => vm.ShowTabCommand.Execute(vm.IsEventSelected ? "map" : "series")),
            [InputActionIds.EventsTimelineTab] = () => _vm is { HasPage: true } vm && ScreenInput.Deferred(() => vm.ShowTabCommand.Execute(vm.IsEventSelected ? "timeline" : "map")),
            [InputActionIds.EventsRead] = () => _vm is { HasPage: true } vm && ScreenInput.Deferred(() => Read(vm)),
            [InputActionIds.EventsSelect] = () => FocusedCard() is { } card && ScreenInput.Deferred(() => _vm?.EventPage.ToggleCardSelectionCommand.Execute(card)),
            [InputActionIds.EventsMarkRead] = () => _vm is { IsEventSelected: true } vm && (FocusedCard() is not null || vm.EventPage.AnyMembersSelected) && ScreenInput.Deferred(() => MarkRead(vm)),
            [InputActionIds.EventsReplay] = () => _vm is { IsEventSelected: true, ShowOverview: true } && ScreenInput.Deferred(() => EventStage.WeaveControl.ToggleReplay()),
            [InputActionIds.EventsMaximize] = () => _vm?.ToggleMapMaximize() == true,
            [InputActionIds.EventsRename] = () => _vm is { HasPage: true, ShowOverview: true } vm && ScreenInput.Deferred(() => Rename(vm)),
            [InputActionIds.EventsMoveEarlier] = () => FocusedCard() is { } card && ScreenInput.Deferred(() => _vm?.EventPage.MoveCardEarlierCommand.Execute(card)),
            [InputActionIds.EventsMoveLater] = () => FocusedCard() is { } card && ScreenInput.Deferred(() => _vm?.EventPage.MoveCardLaterCommand.Execute(card)),
            [InputActionIds.EventsHelp] = () => ScreenInput.Deferred(() => ShowHelp(true)),
        }));

        HelpShell.CloseCommand = new RelayCommand(() => ShowHelp(false));
        AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUpTunnel, RoutingStrategies.Tunnel);
        OverviewScroller.ScrollChanged += (_, _) => UpdateSlimBar();

        _focus = new FocusReclaimer(this, () => DataContext is ContinuityScreenViewModel,
            () => FocusReclaimer.FocusFirstButton(this, b => b.Classes.Contains("segItem") && b.Classes.Contains("active")));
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

    public void FocusEntry() => _focus.Reclaim();

    private Dictionary<string, Func<bool>> UnlessCast(Dictionary<string, Func<bool>> handlers) =>
        handlers.ToDictionary(pair => pair.Key, pair => new Func<bool>(() => _vm?.IsCastKind != true && pair.Value()));

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focus.Reclaim();
        MoveKindThumb();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _vm = DataContext as ContinuityScreenViewModel;
        if (_vm is null)
        {
            return;
        }

        _vm.PropertyChanged += OnViewModelPropertyChanged;
        _vm.Timeline.Sections.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
        MoveKindThumb();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ContinuityScreenViewModel.Page):
                OverviewScroller.Offset = default;
                UpdateSlimBar();
                _focus.ReclaimIfFocusWithinOrNowhere();
                break;
            case nameof(ContinuityScreenViewModel.DetailView):
                UpdateSlimBar();
                _focus.ReclaimIfFocusWithinOrNowhere();
                break;
            case nameof(ContinuityScreenViewModel.KindIndex):
                MoveKindThumb();
                _focus.ReclaimIfFocusWithinOrNowhere();
                break;
            case nameof(ContinuityScreenViewModel.ActiveShelfEvent):
            case nameof(ContinuityScreenViewModel.ActiveShelfContinuity):
                Dispatcher.UIThread.Post(ScrollActiveChipIntoView, DispatcherPriority.Background);
                break;
        }
    }

    private void ScrollActiveChipIntoView()
    {
        if (_vm?.RailItems.FirstOrDefault(r => r.IsActive) is { } active)
        {
            Rail.ScrollIntoView(_vm.RailItems.IndexOf(active));
        }
    }

    private void MoveKindThumb()
    {
        double x = (_vm?.KindIndex ?? 0) * KindWidth;
        KindThumb.RenderTransform = TransformOperations.Parse(string.Create(CultureInfo.InvariantCulture, $"translate({x}px,0px)"));
    }

    private void UpdateSlimBar()
    {
        var stage = _vm is { IsEventSelected: true } ? (Control)EventStage : ContinuityStage;
        SlimBar.IsVisible = _vm is { ShowOverview: true } && OverviewScroller.Offset.Y > stage.Bounds.Bottom;
    }

    private EventCard? FocusedCard() =>
        TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control { DataContext: EventCard card } ? card : null;

    private bool OpenNew()
    {
        if (TopLevel.GetTopLevel(this) is not Window { DataContext: MainViewModel main } || _vm is not { } vm)
        {
            return false;
        }

        return ScreenInput.Deferred(() => main.OpenNewEventDialogCommand.Execute(vm.IsContinuityKind ? "Continuity" : "Event"));
    }

    private static void AddTo(ContinuityScreenViewModel vm)
    {
        if (vm.IsEventSelected)
        {
            vm.ShowTabCommand.Execute("order");
            vm.EventPage.ClosePanelCommand.Execute(null);
            vm.EventPage.ToggleAddIssuesCommand.Execute(null);
        }
        else
        {
            vm.ShowTabCommand.Execute("series");
            vm.ContinuityPage.ToggleAddSeriesCommand.Execute(null);
        }
    }

    private void Read(ContinuityScreenViewModel vm)
    {
        if (FocusedCard() is { } card)
        {
            vm.EventPage.ReadCardCommand.Execute(card);
        }
        else if (vm.IsEventSelected)
        {
            vm.EventPage.ReadStoryCommand.Execute(null);
        }
        else
        {
            vm.ContinuityPage.ContinueReadingCommand.Execute(null);
        }
    }

    private void MarkRead(ContinuityScreenViewModel vm)
    {
        if (vm.EventPage.AnyMembersSelected)
        {
            vm.EventPage.MarkSelectionReadCommand.Execute(null);
        }
        else if (FocusedCard() is { } card)
        {
            vm.EventPage.ToggleCardReadCommand.Execute(card);
        }
    }

    private static void Rename(ContinuityScreenViewModel vm)
    {
        if (vm.IsEventSelected)
        {
            vm.EventPage.BeginRenameCommand.Execute(null);
        }
        else
        {
            vm.ContinuityPage.BeginRenameCommand.Execute(null);
        }
    }

    private static void Refresh(ContinuityScreenViewModel vm)
    {
        vm.RefreshSidebar();
        vm.RefreshContinuitiesSidebar();
        vm.EnsureEventLoaded();
    }

    private bool BackOut()
    {
        if (Peek.IsVisible)
        {
            Peek.IsVisible = false;
            return true;
        }

        if (HelpShell.IsOpen)
        {
            ShowHelp(false);
            return true;
        }

        if (_vm is not { } vm || vm.SmartFill.IsOpen || vm.ContinuityPage.IsComparing)
        {
            return false;
        }

        if (vm.EventPage.IsRenaming)
        {
            vm.EventPage.CancelRenameCommand.Execute(null);
            return true;
        }

        if (vm.EventPage.AnyMembersSelected)
        {
            vm.EventPage.ClearCardSelectionCommand.Execute(null);
            return true;
        }

        if (vm.IsEventSelected && vm.EventPage.IsAddingIssues)
        {
            vm.EventPage.ToggleAddIssuesCommand.Execute(null);
            return true;
        }

        if (vm.IsEventSelected && vm.EventPage.HasPanelCard)
        {
            vm.EventPage.ClosePanelCommand.Execute(null);
            return true;
        }

        if (vm.IsWallOpen)
        {
            vm.ToggleWallCommand.Execute(null);
            return true;
        }

        if (vm.IsSuggestionsOpen)
        {
            vm.ToggleReviewCommand.Execute(null);
            return true;
        }

        return false;
    }

    private void ShowHelp(bool open)
    {
        HelpShell.IsOpen = open;
        if (!open)
        {
            Dispatcher.UIThread.Post(() => _focus.Reclaim(), DispatcherPriority.Loaded);
        }
    }

    private void OnKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (_vm?.IsCastKind == true)
        {
            return;
        }

        if (e.KeyModifiers != KeyModifiers.None || e.Source is TextBox)
        {
            return;
        }

        if (_vm is { IsSuggestionsOpen: true } review && e.Key is Key.A or Key.D)
        {
            e.Handled = true;
            Dispatcher.UIThread.Post(() =>
            {
                if (e.Key == Key.A)
                {
                    review.Suggestions.AcceptFirst();
                }
                else
                {
                    review.Suggestions.DismissFirst();
                }
            });
        }
        else if (e.Key == Key.Space && FocusedCard() is { } card)
        {
            AsyncCoverImage.SetSourceId(PeekImage, card.CoverKey);
            Peek.IsVisible = true;
            e.Handled = true;
        }
    }

    private void OnKeyUpTunnel(object? sender, KeyEventArgs e)
    {
        if (_vm?.IsCastKind == true)
        {
            return;
        }

        if (e.Key == Key.Space && Peek.IsVisible)
        {
            Peek.IsVisible = false;
            e.Handled = true;
        }
    }

    private void OnPeekPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        Dispatcher.UIThread.Post(() => Peek.IsVisible = false);
    }

    private void OnCommandBoxClick(object? sender, RoutedEventArgs e) => _vm?.CommandBoxRequested?.Invoke();

    private void OnHelpClick(object? sender, RoutedEventArgs e) => ShowHelp(true);

    private void OnHelpDoneClick(object? sender, RoutedEventArgs e) => ShowHelp(false);

    private void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm)
        {
            Refresh(vm);
        }
    }

    private void OnSmartFillManyClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm && vm.ActiveEventId is int id)
        {
            vm.SmartFill.Open(id, true);
            vm.SmartFill.OpenBatchCommand.Execute(null);
        }
        else if (_vm?.EventShelfItems.FirstOrDefault() is { } first)
        {
            _vm.SmartFill.Open(first.Id, false);
            _vm.SmartFill.OpenBatchCommand.Execute(null);
        }
    }

    private void OnCoverSizeClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm && sender is MenuItem { Header: string header })
        {
            vm.CoverSize = header.Split(' ')[0];
        }
    }

    private void OnToggleMissingClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm)
        {
            vm.EventPage.ShowMissing = !vm.EventPage.ShowMissing;
        }
    }

    private void OnThemeClick(object? sender, RoutedEventArgs e) => _vm?.ThemeToggleRequested?.Invoke();

    private void OnRailMoreClick(object? sender, RoutedEventArgs e)
    {
        double max = Math.Max(0, RailScroller.Extent.Width - RailScroller.Viewport.Width);
        double next = RailScroller.Offset.X >= max - 1 ? 0 : Math.Min(max, RailScroller.Offset.X + 240);
        RailScroller.Offset = new Vector(next, 0);
    }
}
