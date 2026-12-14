using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Transformation;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class SmartScreen : UserControl
{
    private const double KindWidth = 64;
    private const int MaxSpinSteps = 18;

    private readonly TypeAheadSearch.Buffer _typeAheadBuffer = new();
    private readonly FocusReclaimer _focus;
    private readonly AttachedInputRegistration _screenInput;
    private SmartScreenViewModel? _viewModel;
    private object? _focusBeforeGroupedReview;
    private Control? _menuAnchor;
    private SmartMenu? _menu;
    private DispatcherTimer? _spin;
    private bool _hintsShown;
    private bool _hinting;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    public SmartScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.SmartLists, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.CloseCurrentView] = BackOut,
            [InputActionIds.NewItem] = OpenNewList,
            [InputActionIds.SmartNew] = OpenNewList,
            [InputActionIds.Save] = () => _viewModel is { CanEditRules: true } vm && ScreenInput.Deferred(() =>
            {
                if (vm.CanSaveList)
                {
                    vm.SaveCommand.Execute(null);
                }
            }),
            [InputActionIds.SmartDuplicate] = () => _viewModel is { CanDuplicateList: true } vm && ScreenInput.Deferred(() => vm.DuplicateCommand.Execute(null)),
            [InputActionIds.Refresh] = () => _viewModel is { } vm && ScreenInput.Deferred(vm.RefreshSidebar),
            [InputActionIds.SmartEditRules] = () => _viewModel is { IsListOpen: true, IsPluginList: false } vm && ScreenInput.Deferred(() => vm.ToggleRulesCommand.Execute(null)),
            [InputActionIds.SmartAllLists] = () => _viewModel is { } vm && ScreenInput.Deferred(() => vm.ToggleWallCommand.Execute(null)),
            [InputActionIds.SmartPrevList] = () => _viewModel is { } vm && ScreenInput.Deferred(() => _ = vm.StepList(-1)),
            [InputActionIds.SmartNextList] = () => _viewModel is { } vm && ScreenInput.Deferred(() => _ = vm.StepList(1)),
            [InputActionIds.SmartRename] = () => _viewModel is { IsListOpen: true, CanEditRules: true } vm && ScreenInput.Deferred(() => vm.BeginRenameCommand.Execute(null)),
            [InputActionIds.SmartRead] = () => FocusedCard() is { } card && ScreenInput.Deferred(() => _viewModel?.ReadCardCommand.Execute(card)),
            [InputActionIds.SmartSelect] = () => FocusedCard() is { } card && ScreenInput.Deferred(() => _viewModel?.ToggleSelectCommand.Execute(card)),
            [InputActionIds.SmartMarkRead] = () => _viewModel is { } vm && (FocusedCard() is not null || vm.HasSelection) && ScreenInput.Deferred(() => MarkRead(vm)),
            [InputActionIds.SmartTheme] = () => _viewModel is { ThemeToggleRequested: { } toggle } && ScreenInput.Deferred(toggle),
            [InputActionIds.SmartHelp] = () => ScreenInput.Deferred(() => ShowHelp(true)),
        });

        HelpShell.CloseCommand = new RelayCommand(() => ShowHelp(false));
        StageDotsLayer.AttachedToVisualTree += (_, _) => StartDrift();
        AddHandler(TextInputEvent, OnScreenTextInput, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnScreenKeyDownTunnel, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnScreenKeyUpTunnel, RoutingStrategies.Tunnel);
        NameBox.AddHandler(KeyDownEvent, OnNameBoxKeyDown, RoutingStrategies.Tunnel);
        NameBox.LostFocus += (_, _) => _viewModel?.CommitRenameCommand.Execute(null);
        Main.ScrollChanged += (_, _) => UpdateSlimBar();

        _focus = new FocusReclaimer(this, () => _viewModel is { HasResults: true }, FocusFirstResult);
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += (_, _) =>
        {
            Subscribe(_viewModel, subscribe: false);
            _viewModel = DataContext as SmartScreenViewModel;
            Subscribe(_viewModel, subscribe: true);
            MoveKindThumb();
        };
        AttachedToVisualTree += (_, _) =>
        {
            _focus.Reclaim();
            ShowHints();
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    private bool OpenNewList() => _viewModel is { } vm && ScreenInput.Deferred(() => vm.OpenGalleryCommand.Execute(null));

    private void MarkRead(SmartScreenViewModel vm)
    {
        if (FocusedCard() is { } card)
        {
            vm.MarkCardRead(card);
        }
        else
        {
            vm.MarkSelectionReadCommand.Execute(null);
        }
    }

    private SmartResultCard? FocusedCard() =>
        TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control { DataContext: SmartResultCard card } control && CardList.IsVisualAncestorOf(control)
            ? card
            : null;

    private void Subscribe(SmartScreenViewModel? vm, bool subscribe)
    {
        if (vm is null)
        {
            return;
        }

        if (subscribe)
        {
            vm.Cards.CollectionChanged += OnResultsChanged;
            vm.PropertyChanged += OnViewModelPropertyChanged;
            vm.SurpriseRequested += OnSurpriseRequested;
        }
        else
        {
            vm.Cards.CollectionChanged -= OnResultsChanged;
            vm.PropertyChanged -= OnViewModelPropertyChanged;
            vm.SurpriseRequested -= OnSurpriseRequested;
        }
    }

    private void OnResultsChanged(object? sender, NotifyCollectionChangedEventArgs e) => _focus.ReclaimIfFocusWithinOrNowhere();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SmartScreenViewModel.ShowDraftBar) or nameof(SmartScreenViewModel.ShowSelectionBar))
        {
            UpdateHints();
        }

        switch (e.PropertyName)
        {
            case nameof(SmartScreenViewModel.IsGroupedReviewOpen):
                OnGroupedReviewChanged();
                break;
            case nameof(SmartScreenViewModel.KindFilter):
                MoveKindThumb();
                break;
            case nameof(SmartScreenViewModel.IsRenaming) when _viewModel is { IsRenaming: true }:
                Dispatcher.UIThread.Post(() =>
                {
                    NameBox.Focus(NavigationMethod.Tab);
                    NameBox.SelectAll();
                }, DispatcherPriority.Loaded);
                break;
            case nameof(SmartScreenViewModel.ListName):
                Dispatcher.UIThread.Post(ScrollActiveChipIntoView, DispatcherPriority.Background);
                DealFan();
                break;
            case nameof(SmartScreenViewModel.Eyebrow):
            case nameof(SmartScreenViewModel.ListBrush):
                Main.Offset = default;
                break;
            case nameof(SmartScreenViewModel.MatchCount):
                BumpTally();
                break;
            case nameof(SmartScreenViewModel.IsListOpen):
            case nameof(SmartScreenViewModel.IsWallOpen):
                UpdateSlimBar();
                break;
        }
    }

    private void OnGroupedReviewChanged()
    {
        if (_viewModel is null)
        {
            return;
        }

        if (_viewModel.IsGroupedReviewOpen)
        {
            _focusBeforeGroupedReview = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            Dispatcher.UIThread.Post(() => FocusReclaimer.FocusFirstButton(GroupedReviewPanel), DispatcherPriority.Loaded);
            return;
        }

        var previous = _focusBeforeGroupedReview as InputElement;
        _focusBeforeGroupedReview = null;
        Dispatcher.UIThread.Post(() =>
        {
            if (previous is { IsEffectivelyVisible: true } && TopLevel.GetTopLevel(previous) is not null)
            {
                previous.Focus(NavigationMethod.Directional);
            }
            else
            {
                _focus.Reclaim();
            }
        }, DispatcherPriority.Loaded);
    }

    private void MoveKindThumb()
    {
        double x = (_viewModel?.KindIndex ?? 0) * KindWidth;
        KindThumb.RenderTransform = TransformOperations.Parse(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"translate({x}px,0px)"));
    }

    private void BumpTally()
    {
        if (!MotionPolicy.AllowsMotion(MotionRole.Acknowledge))
        {
            return;
        }

        var spec = MotionTokens.Get(MotionRole.Acknowledge);
        TallyNumber.Transitions = null;
        TallyNumber.RenderTransform = TransformOperations.Parse("translateY(-6px)");
        Dispatcher.UIThread.Post(() =>
        {
            TallyNumber.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = spec.Move + spec.Move }];
            TallyNumber.RenderTransform = TransformOperations.Parse("translateY(0px)");
        }, DispatcherPriority.Background);
    }

    private void StartDrift()
    {
        if (!MotionPolicy.AllowsContinuous() || ElementComposition.GetElementVisual(StageDotsLayer) is not { } visual)
        {
            return;
        }

        var drift = visual.Compositor.CreateVector3KeyFrameAnimation();
        drift.Target = "Translation";
        drift.InsertKeyFrame(0f, new System.Numerics.Vector3(0, 0, 0), new Avalonia.Animation.Easings.LinearEasing());
        drift.InsertKeyFrame(1f, new System.Numerics.Vector3(9, 9, 0), new Avalonia.Animation.Easings.LinearEasing());
        drift.Duration = TimeSpan.FromSeconds(2.4);
        drift.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("Translation", drift);
    }

    private void DealFan()
    {
        if (!MotionPolicy.AllowsMotion(MotionRole.Reveal))
        {
            return;
        }

        var spec = MotionTokens.Get(MotionRole.Reveal);
        Fan.Transitions = null;
        Fan.RenderTransform = TransformOperations.Parse("translateY(24px)");
        Fan.Opacity = 0;
        Dispatcher.UIThread.Post(() =>
        {
            Fan.Transitions =
            [
                new Avalonia.Animation.DoubleTransition { Property = OpacityProperty, Duration = spec.Fade },
                new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = spec.Move + spec.Move },
            ];
            Fan.RenderTransform = TransformOperations.Parse("translateY(0px)");
            Fan.Opacity = 1;
        }, DispatcherPriority.Background);
    }

    private void UpdateSlimBar() =>
        SlimBar.IsVisible = _viewModel is { IsListOpen: true } && Main.Offset.Y > Stage.Bounds.Bottom;

    private void ScrollActiveChipIntoView()
    {
        if (_viewModel?.RailLists.FirstOrDefault(s => s.IsActive) is { } active)
        {
            Rail.ContainerFromItem(active)?.BringIntoView();
        }
    }

    private void ShowHints()
    {
        if (_hintsShown)
        {
            return;
        }

        _hintsShown = true;
        _hinting = true;
        UpdateHints();
        DispatcherTimer.RunOnce(() =>
        {
            _hinting = false;
            UpdateHints();
        }, TimeSpan.FromSeconds(7));
    }

    private void UpdateHints() =>
        KeyHints.IsVisible = _hinting && _viewModel is not ({ ShowDraftBar: true } or { ShowSelectionBar: true });

    private void ShowHelp(bool open)
    {
        HelpShell.IsOpen = open;
        if (!open)
        {
            Dispatcher.UIThread.Post(() => _focus.Reclaim(), DispatcherPriority.Loaded);
        }
    }

    private void ShowMenu(Control anchor, SmartMenu? menu)
    {
        if (menu is null)
        {
            return;
        }

        CloseMenu(restoreFocus: false);
        _menu = menu;
        _menuAnchor = anchor;
        menu.CloseRequested += OnMenuCloseRequested;
        MenuView.DataContext = menu;
        MenuPopup.PlacementTarget = anchor;
        MenuPopup.IsOpen = true;
        Dispatcher.UIThread.Post(MenuView.FocusFirst, DispatcherPriority.Loaded);
    }

    private void OnMenuCloseRequested() => Dispatcher.UIThread.Post(() => CloseMenu(restoreFocus: true));

    private void CloseMenu(bool restoreFocus)
    {
        if (_menu is not null)
        {
            _menu.CloseRequested -= OnMenuCloseRequested;
            _menu = null;
        }

        MenuPopup.IsOpen = false;
        if (restoreFocus && _menuAnchor is { IsEffectivelyVisible: true } anchor && TopLevel.GetTopLevel(anchor) is not null)
        {
            anchor.Focus(NavigationMethod.Directional);
        }
        else if (restoreFocus)
        {
            _focus.Reclaim();
        }
    }

    private void OnTokenClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } vm || sender is not Button { DataContext: SentenceToken token } button)
        {
            return;
        }

        if (token.Kind == SentenceTokenKind.Connector)
        {
            Dispatcher.UIThread.Post(() => vm.ToggleConnector(token));
            return;
        }

        var anchor = (Control?)button.FindAncestorOfType<ItemsControl>() ?? button;
        var placement = button.TranslatePoint(default, anchor) ?? default;
        MenuPopup.HorizontalOffset = placement.X;
        MenuPopup.VerticalOffset = placement.Y + button.Bounds.Height - anchor.Bounds.Height + 4;
        ShowMenu(anchor, vm.MenuFor(token));
    }

    private void ShowButtonMenu(object? sender, Func<SmartScreenViewModel, SmartMenu> build)
    {
        if (_viewModel is { } vm && sender is Control anchor)
        {
            MenuPopup.HorizontalOffset = 0;
            MenuPopup.VerticalOffset = 4;
            ShowMenu(anchor, build(vm));
        }
    }

    private void OnViewClick(object? sender, RoutedEventArgs e) => ShowButtonMenu(sender, vm => vm.ViewMenu());

    private void OnSortClick(object? sender, RoutedEventArgs e) => ShowButtonMenu(sender, vm => vm.SortMenu());

    private void OnMoreClick(object? sender, RoutedEventArgs e) => ShowButtonMenu(sender, vm => vm.OverflowMenu(next =>
    {
        Dispatcher.UIThread.Post(() => ShowMenu(MoreButton, next), DispatcherPriority.Background);
        return true;
    }));

    private void OnAddToReadingListClick(object? sender, RoutedEventArgs e) => ShowButtonMenu(sender, vm => vm.ReadingListMenu(everything: false));

    private void OnAddToCollectionClick(object? sender, RoutedEventArgs e) => ShowButtonMenu(sender, vm => vm.CollectionMenu(everything: false));

    private void OnCommandBoxClick(object? sender, RoutedEventArgs e) => _viewModel?.CommandBoxRequested?.Invoke();

    private void OnHelpClick(object? sender, RoutedEventArgs e) => ShowHelp(true);

    private void OnHelpDoneClick(object? sender, RoutedEventArgs e) => ShowHelp(false);

    private void OnRailMoreClick(object? sender, RoutedEventArgs e)
    {
        double max = Math.Max(0, RailScroller.Extent.Width - RailScroller.Viewport.Width);
        double next = RailScroller.Offset.X >= max - 1 ? 0 : Math.Min(max, RailScroller.Offset.X + 240);
        RailScroller.Offset = new Vector(next, 0);
    }

    private void OnNameBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel?.CommitRenameCommand.Execute(null);
        }
        else if (e.Key == Key.Escape)
        {
            _viewModel?.CancelRenameCommand.Execute(null);
        }
        else
        {
            return;
        }

        e.Handled = true;
        Dispatcher.UIThread.Post(() => NameButton.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
    }

    private void OnSurpriseRequested(SmartResultCard fallback)
    {
        var realized = CardList.GetRealizedContainers()
            .Select(c => c.DataContext)
            .OfType<SmartResultCard>()
            .ToList();
        if (_viewModel is not { } vm || realized.Count == 0)
        {
            _viewModel?.AnnounceSurprise(fallback);
            return;
        }

        var unread = realized.Where(c => !c.IsFinished).ToList();
        var target = (unread.Count > 0 ? unread : realized)[Random.Shared.Next(unread.Count > 0 ? unread.Count : realized.Count)];
        _spin?.Stop();
        foreach (var card in realized)
        {
            card.IsSpotlit = false;
        }

        if (!MotionPolicy.AllowsMotion(MotionRole.Replace))
        {
            Land(vm, target);
            return;
        }

        int last = Math.Min(MaxSpinSteps, realized.Count + realized.IndexOf(target));
        int offset = ((realized.IndexOf(target) - last) % realized.Count + realized.Count) % realized.Count;
        int step = 0;
        _spin = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _spin.Tick += (_, _) =>
        {
            realized[(offset + step + realized.Count - 1) % realized.Count].IsSpotlit = false;
            if (step >= last)
            {
                _spin?.Stop();
                Land(vm, target);
                return;
            }

            realized[(offset + step) % realized.Count].IsSpotlit = true;
            step++;
            _spin.Interval = TimeSpan.FromMilliseconds(60 + (step * 4));
        };
        _spin.Start();
    }

    private void Land(SmartScreenViewModel vm, SmartResultCard target)
    {
        target.IsSpotlit = true;
        if (CardList.ContainerFromItem(target) is { } container)
        {
            container.BringIntoView();
        }

        vm.AnnounceSurprise(target);
    }

    private void FocusFirstResult()
    {
        if (_viewModel is not { Cards.Count: > 0 } vm || !CardList.IsEffectivelyVisible)
        {
            return;
        }

        if (!GridFocusHelper.FocusItem(CardList, vm.Cards[0]))
        {
            FocusReclaimer.FocusFirstButton(CardList);
        }
    }

    private void OnScreenTextInput(object? sender, TextInputEventArgs e)
    {
        if (e.Source is TextBox || string.IsNullOrEmpty(e.Text) || e.Text == " " || FocusedCard() is null)
        {
            return;
        }

        bool handled = false;
        foreach (char c in e.Text)
        {
            handled = HandleTypeAhead(c);
        }

        if (handled)
        {
            e.Handled = true;
        }
    }

    private bool HandleTypeAhead(char typed) =>
        TypeAheadSearch.TryHandleTextInput<object>(
            _typeAheadBuffer, typed, CardList,
            item => item is SmartResultCard card ? card.Name : string.Empty,
            clearSelection: () => { });

    private void OnScreenKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Escape && BackOut())
        {
            e.Handled = true;
            return;
        }

        if (e.Source is TextBox)
        {
            return;
        }

        if (e.Key == Key.Back && FocusedCard() is not null && HandleTypeAhead('\b'))
        {
            e.Handled = true;
        }
        else if (e.Key == Key.Space && FocusedCard() is { } card)
        {
            PeekCover.DataContext = card;
            Peek.IsVisible = true;
            e.Handled = true;
        }
        else if (e.Source is Button { DataContext: SmartResultCard } button && button.Classes.Contains("smartCard")
                 && GridKeyboardNavigation.TryHandleArrowKey(CardList, button, e.Key))
        {
            e.Handled = true;
        }
    }

    private void OnScreenKeyUpTunnel(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && Peek.IsVisible)
        {
            Peek.IsVisible = false;
            e.Handled = true;
        }
    }

    private bool BackOut()
    {
        if (MenuPopup.IsOpen)
        {
            CloseMenu(restoreFocus: true);
            return true;
        }

        if (Peek.IsVisible)
        {
            Peek.IsVisible = false;
            return true;
        }

        if (_viewModel is { IsGroupedReviewOpen: true } review)
        {
            review.CloseGroupedReviewCommand.Execute(null);
            return true;
        }

        if (HelpShell.IsOpen)
        {
            ShowHelp(false);
            return true;
        }

        if (_viewModel is not { } vm || vm.Gallery.IsOpen)
        {
            return false;
        }

        if (vm.IsRenaming)
        {
            vm.CancelRenameCommand.Execute(null);
            Dispatcher.UIThread.Post(() => NameButton.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
            return true;
        }

        if (vm.HasSelection)
        {
            vm.ClearSelectionCommand.Execute(null);
            return true;
        }

        if (vm.ShowRulesPanel)
        {
            vm.CloseRulesCommand.Execute(null);
            return true;
        }

        return false;
    }

    private void OnPeekPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        Dispatcher.UIThread.Post(() => Peek.IsVisible = false);
    }
}
