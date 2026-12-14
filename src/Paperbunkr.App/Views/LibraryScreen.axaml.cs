using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.LibraryActions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public partial class LibraryScreen : UserControl
{
    private readonly TypeAheadSearch.Buffer _typeAheadBuffer = new();

    private readonly FocusReclaimer _focus;

    private int? _lastGridIndex;

    private readonly AttachedInputRegistration _libraryInput;

    public IInputService InputService
    {
        get => _libraryInput.Service;
        set => _libraryInput.Service = value;
    }

    public LibraryScreen()
    {
        InitializeComponent();
        _focus = new FocusReclaimer(this, () => ActiveGridItemsControl() is not null,
            () => VirtualizedFocus.FocusIndex(ActiveGridItemsControl()!, _lastGridIndex ?? 0, 1));
        AddHandler(KeyDownEvent, OnLibraryScreenKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnScreenPointerPressedTunnel, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnScreenCardKeyDownTunnel, RoutingStrategies.Tunnel);
        AttachDetailsHeaderDrag();
        _libraryInput = new AttachedInputRegistration(this, InputScope.Library, OnLibraryInputAction, service: InputServiceLocator.Current, focusRoot: () => this);
        AddHandler(TextInputEvent, OnLibraryScreenTextInput, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnPeekEscape, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnSpaceDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnSpaceUp, RoutingStrategies.Tunnel);
        AttachedToVisualTree += (_, _) => ShowKeyHints();
        DataContextChanged += (_, _) => WatchForGlide();
        Toolbar.FocusGridRequested += (_, _) => FocusFirstGridItem();
        DataContextChanged += OnDataContextChanged;
        ApplySelectionCheckboxSetting();
        AddHandler(ScrollViewer.ScrollChangedEvent, OnAnyScrollChanged);
        AddHandler(GotFocusEvent, (_, _) =>
        {
            if (ActiveGridItemsControl() is { } active && VirtualizedFocus.FocusedIndex(active) is var index and >= 0)
            {
                _lastGridIndex = index;
            }
        });
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };
    }

    private string? _railCurrentLetter;

    private void UpdatePinnedGroupHeader()
    {
        var pinned = FindPinnedGroup();
        if (pinned is null)
        {
            if (PinnedGroupHeader.IsVisible)
            {
                PinnedGroupHeader.IsVisible = false;
            }

            return;
        }

        var (header, count) = pinned.Value;
        if (PinnedGroupHeaderText.Text != header)
        {
            PinnedGroupHeaderText.Text = header;
        }

        string countText = count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        if (PinnedGroupHeaderCount.Text != countText)
        {
            PinnedGroupHeaderCount.Text = countText;
        }

        PinnedGroupHeader.IsVisible = true;
    }

    private const double PinnedGroupHeaderHandOff = 44;

    private (string Header, int Count)? FindPinnedGroup()
    {
        ScrollViewer? viewer = PosterGridScrollViewer.IsEffectivelyVisible ? PosterGridScrollViewer
            : PanoramaScrollViewer.IsEffectivelyVisible ? PanoramaScrollViewer
            : null;
        if (viewer is null || viewer.Offset.Y <= 0 || viewer.Content is not Panel host)
        {
            return null;
        }

        foreach (var granularity in host.Children.OfType<Panel>())
        {
            if (!granularity.IsVisible)
            {
                continue;
            }

            foreach (var groups in granularity.Children.OfType<ItemsControl>())
            {
                if (!groups.IsVisible)
                {
                    continue;
                }

                foreach (var container in groups.GetRealizedContainers())
                {
                    (string Header, int Count)? group = container.DataContext switch
                    {
                        SeriesCardGroup s => (s.Header, s.Items.Count),
                        IssueListRowGroup r => (r.Header, r.Items.Count),
                        _ => null,
                    };
                    if (group is null)
                    {
                        return null;
                    }

                    if (container.TranslatePoint(default, viewer) is not { } top)
                    {
                        continue;
                    }

                    if (top.Y < 0 && top.Y + container.Bounds.Height > PinnedGroupHeaderHandOff)
                    {
                        return group;
                    }
                }
            }
        }

        return null;
    }

    private void OnAnyScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        UpdatePinnedGroupHeader();
        ReportBannerScroll(e);
        UpdateSlimResume(e);

        if (DataContext is not LibraryScreenViewModel vm || !vm.ShowAlphabetIndex || e.Source is not ScrollViewer scrollViewer)
        {
            return;
        }

        string? letter = CurrentLetterInView(scrollViewer, vm);
        if (letter == _railCurrentLetter)
        {
            return;
        }

        _railCurrentLetter = letter;
        foreach (var button in AlphabetRail.GetVisualDescendants().OfType<Button>())
        {
            button.Classes.Set("current", letter is not null && Equals(button.Tag, letter));
        }
    }

    private void ReportBannerScroll(ScrollChangedEventArgs e)
    {
        if (DataContext is not LibraryScreenViewModel vm || e.Source is not ScrollViewer scrollViewer || !IsInListArea(scrollViewer))
        {
            return;
        }

        bool scrollsVertically = scrollViewer.Extent.Height > scrollViewer.Viewport.Height + 1;
        if (e.OffsetDelta.Y != 0 || (scrollsVertically && e.ViewportDelta.Y != 0))
        {
            vm.ReportListScroll(scrollViewer.Offset.Y);
        }
    }

    private bool IsInListArea(Visual control)
    {
        Visual? child = control;
        while (child is not null && child.GetVisualParent() is { } parent && !ReferenceEquals(parent, RootGrid))
        {
            child = parent;
        }

        return child is Control top && ReferenceEquals(top.GetVisualParent(), RootGrid) && Grid.GetRow(top) == 2 && Grid.GetColumn(top) != 2;
    }

    private string? CurrentLetterInView(ScrollViewer scrollViewer, LibraryScreenViewModel vm)
    {
        if (vm.ViewMode is LibraryViewMode.List or LibraryViewMode.DetailsTable)
        {
            var box = (vm.ViewMode, vm.IsSeriesGranularity) switch
            {
                (LibraryViewMode.List, false) => ListModeIssueBox,
                (LibraryViewMode.List, true) => ListModeSeriesBox,
                (LibraryViewMode.DetailsTable, false) => DetailsModeIssueBox,
                (LibraryViewMode.DetailsTable, true) => DetailsModeSeriesBox,
                _ => null,
            };
            if (box?.ItemsPanelRoot is VirtualizingStackPanel panel && box.ItemsSource is System.Collections.IList items
                && panel.FirstRealizedIndex is >= 0 and int first && first < items.Count)
            {
                return AlphabetIndexEntry.LetterForItem(items[first]);
            }

            return null;
        }

        var geometry = GetGridScrollGeometry(vm.GridCoverFit, vm);
        if (!ReferenceEquals(scrollViewer, geometry.ScrollViewer))
        {
            return null;
        }

        if (vm.IsGrouped)
        {
            foreach (var itemsControl in scrollViewer.GetVisualDescendants().OfType<ItemsControl>())
            {
                if (!itemsControl.IsEffectivelyVisible || itemsControl.ItemsSource is not System.Collections.IList groups || groups.Count == 0
                    || AlphabetIndexEntry.LetterForItem(groups[0]) is null || groups[0] is not (SeriesCardGroup or IssueListRowGroup))
                {
                    continue;
                }

                for (int i = 0; i < groups.Count; i++)
                {
                    if (itemsControl.ContainerFromIndex(i) is Control container
                        && container.TranslatePoint(new Point(0, container.Bounds.Height), scrollViewer) is { Y: > 0 })
                    {
                        return AlphabetIndexEntry.LetterForItem(groups[i]);
                    }
                }
            }

            return null;
        }

        System.Collections.IList flat = vm.IsSeriesGranularity ? vm.Covers : vm.IssueList.Rows;
        if (flat.Count == 0)
        {
            return null;
        }

        int itemsPerRow = Math.Max(1, (int)(scrollViewer.Bounds.Width / (geometry.CardWidth + geometry.Margin)));
        int firstRow = (int)Math.Max(0, (scrollViewer.Offset.Y - ContinueStripHeight(scrollViewer)) / (geometry.CardHeight + geometry.Margin));
        int index = Math.Clamp(firstRow * itemsPerRow, 0, flat.Count - 1);
        return AlphabetIndexEntry.LetterForItem(flat[index]);
    }

    private void ApplySelectionCheckboxSetting()
        => RootGrid.Classes.Set("selectionCheckboxOff", !CosmeticThumbnailSettings.ShowSelectionCheckbox);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AsyncCoverImage.NoteRenderScaling(TopLevel.GetTopLevel(this)?.RenderScaling);
        CosmeticThumbnailSettings.OverlaySettingsChanged += ApplySelectionCheckboxSetting;
        ApplySelectionCheckboxSetting();
        _focus.Reclaim();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CosmeticThumbnailSettings.OverlaySettingsChanged -= ApplySelectionCheckboxSetting;
        base.OnDetachedFromVisualTree(e);
    }

    private LibraryScreenViewModel? _wiredViewModel;

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is LibraryScreenViewModel vm && !ReferenceEquals(vm, _wiredViewModel))
        {
            _wiredViewModel = vm;
            vm.ScrollToIndexRequested += index => ScrollToIndex(index, vm);

            vm.ScrollToTopRequested += () => ScrollToIndex(0, vm);

            var previewColumn = RootGrid.ColumnDefinitions[2];
            const double previewColumnMinWidth = 280;

            void SyncPreviewColumnWidth()
            {
                previewColumn.MinWidth = vm.ShowPreviewPanelColumn ? previewColumnMinWidth : 0;
                previewColumn.Width = vm.ShowPreviewPanelColumn
                    ? new GridLength(vm.LibraryPreviewPanelWidth)
                    : new GridLength(0);
            }

            SyncPreviewColumnWidth();
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(vm.ShowPreviewPanelColumn))
                {
                    SyncPreviewColumnWidth();
                }

                if (args.PropertyName is nameof(vm.ViewMode) or nameof(vm.GridCoverFit) or nameof(vm.Granularity))
                {
                    _focus.Reclaim();
                }
            };
            previewColumn.PropertyChanged += (_, args) =>
            {
                if (args.Property == ColumnDefinition.WidthProperty && previewColumn.Width.Value > 0)
                {
                    vm.LibraryPreviewPanelWidth = previewColumn.Width.Value;
                }
            };

            vm.GridCoverFitChanging += () => CaptureGridScrollPosition(vm.GridCoverFit, vm);
            vm.GridCoverFitChanged += () => Dispatcher.UIThread.Post(() => RestoreGridScrollPosition(vm.GridCoverFit, vm));

            vm.IssueList.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(IssueListScreenViewModel.IsGrouped))
                {
                    _focus.Reclaim();
                }
            };

            vm.Covers.CollectionChanged += (_, _) => _focus.Reclaim();
            vm.Groups.CollectionChanged += (_, _) => _focus.Reclaim();
            vm.Groups.CollectionChanged += (_, _) => Dispatcher.UIThread.Post(UpdatePinnedGroupHeader, DispatcherPriority.Background);
            vm.IssueList.Groups.CollectionChanged += (_, _) => Dispatcher.UIThread.Post(UpdatePinnedGroupHeader, DispatcherPriority.Background);
            vm.FlatCovers.CollectionChanged += (_, _) => _focus.Reclaim();
            vm.IssueList.Rows.CollectionChanged += (_, _) => _focus.Reclaim();
            vm.IssueList.FlatRows.CollectionChanged += (_, _) => _focus.Reclaim();
        }
    }

    private void OnLibraryInputAction(InputActionEventArgs e)
    {
        if (DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        switch (e.Action.Id)
        {
            case InputActionIds.FocusSearch:
                Toolbar.FocusSearchBox();
                e.Handled = true;
                return;
            case InputActionIds.LibraryCommandBox:
                vm.OpenCommandBoxCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryReadFocused:
                ScreenInput.Deferred(() => vm.ReadFocusedCommand.Execute(null));
                e.Handled = true;
                return;
            case InputActionIds.LibraryMarkFocusedRead:
                ScreenInput.Deferred(() => vm.MarkFocusedReadCommand.Execute(null));
                e.Handled = true;
                return;
            case InputActionIds.LibrarySelectFocused:
                vm.SelectFocusedCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryToggleStage:
                vm.ToggleStageCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryCoverSize:
                vm.ToggleCoverSizeCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryNewsprint:
                vm.ToggleNewsprintCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryShortcutSheet:
                vm.ShowShortcutSheetCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryPeek:
                vm.TogglePeekCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibrarySurprise:
                vm.SurpriseMeCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.ToggleLibraryPreview:
                vm.ToggleLibraryPreviewPanelCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.ListOptions:
                vm.ListLayouts.ShowListOptionsCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.SaveListLayout:
                vm.ListLayouts.SaveLayoutAsCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.EditListLayouts:
                vm.ListLayouts.ShowEditLayoutsCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.Refresh:
                Dispatcher.UIThread.Post(vm.LoadFromDatabase);
                e.Handled = true;
                return;
            case InputActionIds.CloseCurrentView:
                if (ActiveGridItemsControl() is { } grid && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
                    && PreviewPanel.IsVisualAncestorOf(focused))
                {
                    VirtualizedFocus.FocusIndex(grid, _lastGridIndex ?? 0, 1);
                    e.Handled = true;
                }

                return;
            case InputActionIds.TabNext:
            case InputActionIds.TabPrevious:
                int lensStep = e.Action.Id == InputActionIds.TabNext ? 1 : -1;
                Dispatcher.UIThread.Post(() => TabStrip.Step(Toolbar, lensStep));
                e.Handled = true;
                return;
            case InputActionIds.LibrarySelectAll:
                vm.SelectAllVisibleCommand.Execute(null);
                e.Handled = true;
                return;
            case InputActionIds.LibraryDeleteSelection:
                vm.DeleteCurrentSelectionCommand.Execute(null);
                e.Handled = true;
                return;
        }

        if (PluginInputActions.IsPluginAction(e.Action.Id))
        {
            if (vm.LibraryPluginCommands.Any(c => PluginInputActions.IdFor(c) == e.Action.Id) && vm.SelectionBarIssueIds().Count > 0)
            {
                string pluginActionId = e.Action.Id;
                Avalonia.Threading.Dispatcher.UIThread.Post(() => vm.RunPluginAction(pluginActionId));
                e.Handled = true;
            }

            return;
        }

        if (!LibraryActionCatalog.KeyActions.ContainsKey(e.Action.Id))
        {
            return;
        }

        if (new LibraryActionCatalog(vm, _libraryInput.Service).TryGetKeyCommand(e.Action.Id, out var command, out var parameter))
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => command!.Execute(parameter));
            e.Handled = true;
        }
        else if (e.Action.Id == InputActionIds.LibraryEdit)
        {
            vm.BulkEditCurrentSelectionCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnLibraryScreenKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox || e.Key != Key.Back || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (HandleTypeAhead('', e.Source))
        {
            e.Handled = true;
        }
    }

    private const double SlimResumeOffset = 280;

    private void UpdateSlimResume(ScrollChangedEventArgs e)
    {
        if (e.Source is not ScrollViewer viewer || DataContext is not LibraryScreenViewModel vm
            || viewer.Content is not Panel host || !host.Children.OfType<LibraryContinueStrip>().Any())
        {
            return;
        }

        SlimResume.IsVisible = vm.ShowContinueStrip && viewer.Offset.Y > SlimResumeOffset;
    }

    private bool TryFocusStage()
    {
        var hero = this.GetVisualDescendants().OfType<LibraryContinueStrip>()
            .Where(strip => strip.IsEffectivelyVisible)
            .SelectMany(strip => strip.GetVisualDescendants().OfType<Button>())
            .FirstOrDefault(button => button.Classes.Contains("clickCard") && button.IsEffectivelyVisible);
        if (hero is null)
        {
            return false;
        }

        hero.Focus(NavigationMethod.Directional);
        FocusReclaimer.BringIntoViewWithRing(hero);
        return true;
    }

    private static bool s_hintsShown;

    private void ShowKeyHints()
    {
        if (s_hintsShown)
        {
            return;
        }

        s_hintsShown = true;
        KeyHints.IsVisible = true;
        DispatcherTimer.RunOnce(() => KeyHints.IsVisible = false, TimeSpan.FromSeconds(8));
    }

    private LibraryScreenViewModel? _glideSource;

    private void WatchForGlide()
    {
        if (_glideSource is not null)
        {
            _glideSource.PropertyChanged -= OnGlideTrigger;
        }

        _glideSource = DataContext as LibraryScreenViewModel;
        if (_glideSource is not null)
        {
            _glideSource.PropertyChanged += OnGlideTrigger;
        }
    }

    private void OnGlideTrigger(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryScreenViewModel.ActiveLens) or nameof(LibraryScreenViewModel.ResultSummary)
            or nameof(LibraryScreenViewModel.ActiveSortLabel) or nameof(LibraryScreenViewModel.GridDensity))
        {
            CardGlide.Arm(this);
        }
    }

    private static Button? CardFrom(object? source) =>
        source is Button button && button.Classes.Contains("card") && button.DataContext is IssueListRow or SeriesCardSample ? button : null;

    private void OnSpaceDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None || CardFrom(e.Source) is not { } card
            || DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        vm.PeekAt(card.DataContext);
        e.Handled = true;
    }

    private void OnSpaceUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && DataContext is LibraryScreenViewModel { IsPeeking: true } vm)
        {
            vm.ClosePeekCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnPeekEscape(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is LibraryScreenViewModel { IsPeeking: true } vm)
        {
            vm.ClosePeekCommand.Execute(null);
            e.Handled = true;
        }
    }

    private bool HandleTypeAhead(char typedChar, object? source)
    {
        if (DataContext is not LibraryScreenViewModel vm || source is not Control control ||
            control.FindAncestorOfType<ItemsControl>() is not { } itemsControl)
        {
            return false;
        }

        return TypeAheadSearch.TryHandleTextInput<object>(
            _typeAheadBuffer, typedChar, itemsControl,
            item => item switch { IssueListRow row => row.SeriesName, SeriesCardSample card => card.Name, _ => string.Empty },
            () =>
            {
                vm.ClearSelectionCommand.Execute(null);
                vm.ClearSeriesSelectionCommand.Execute(null);
            });
    }

    private void OnLibraryScreenTextInput(object? sender, TextInputEventArgs e)
    {
        if (e.Source is TextBox || string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        bool handled = false;
        foreach (char c in e.Text)
        {
            handled = HandleTypeAhead(c, e.Source);
        }

        if (handled)
        {
            e.Handled = true;
        }
    }

    private ItemsControl? ActiveGridItemsControl() =>
        this.GetVisualDescendants().OfType<ItemsControl>().FirstOrDefault(ic =>
            ic.IsEffectivelyVisible && ic.ItemCount > 0 && ic.ContainerFromIndex(0) is { } first
            && (first is Button { Classes: var classes } && classes.Contains("card")
                || first.GetVisualDescendants().OfType<Button>().Any(b => b.Classes.Contains("card"))));

    private void FocusFirstGridItem()
    {
        if (ActiveGridItemsControl()?.ContainerFromIndex(0) is not Control container)
        {
            return;
        }

        var target = container.Focusable
            ? container
            : container.GetVisualDescendants().OfType<InputElement>().FirstOrDefault(c => c.Focusable);
        target?.Focus();
    }

    private void OnAddIssueBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is LibraryScreenViewModel vm)
        {
            vm.CloseAddIssueCommand.Execute(null);
        }
    }

    private void OnCardKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not Button { DataContext: { } item } button ||
            button.FindAncestorOfType<ItemsControl>() is not { } itemsControl)
        {
            return;
        }

        if ((item is IssueListRow or SeriesCardSample) && e.Key == Key.Enter)
        {
            OpenCard(item);
            e.Handled = true;
            return;
        }

        Action<object>? extendSelection = null;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && DataContext is LibraryScreenViewModel vm)
        {
            extendSelection = target =>
            {
                switch (target)
                {
                    case IssueListRow row:
                        vm.ToggleIssueSelection(row, isShiftHeld: true);
                        break;
                    case SeriesCardSample card:
                        vm.ToggleSeriesSelection(card, isShiftHeld: true);
                        break;
                }
            };
        }

        if ((item is IssueListRow or SeriesCardSample) && GridKeyboardNavigation.TryHandleArrowKey(itemsControl, button, e.Key, extendSelection))
        {
            e.Handled = true;
        }
    }

    private void OnCardDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Button { DataContext: { } item } && item is IssueListRow or SeriesCardSample)
        {
            OpenCard(item);
        }
    }

    private void OpenCard(object item)
    {
        if (DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        switch (item)
        {
            case IssueListRow row:
                vm.IssueList.OpenIssueCommand.Execute(row);
                break;
            case SeriesCardSample card:
                vm.SelectCardCommand.Execute(card);
                break;
        }
    }

    private void OnCardGotFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: { } item } || DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        vm.ClearPreviewDrill();

        switch (item)
        {
            case IssueListRow row:
                vm.PreviewIssue = row;
                break;
            case SeriesCardSample card:
                vm.PreviewSeries = card;
                break;
        }
    }

    private void OnTilePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Button { DataContext: IssueListRow row } button || DataContext is not LibraryScreenViewModel viewModel)
        {
            return;
        }

        button.Focus();

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        viewModel.ToggleIssueSelection(row, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        e.Handled = true;
    }

    private void OnScreenPointerPressedTunnel(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            e.Source is not Visual source ||
            source.FindAncestorOfType<Button>(includeSelf: true) is not { } button ||
            !button.Classes.Contains("card"))
        {
            return;
        }

        switch (button.DataContext)
        {
            case IssueListRow:
                OnTilePointerPressed(button, e);
                break;
            case SeriesCardSample:
                OnSeriesTilePointerPressed(button, e);
                break;
            case LibraryTile tile:
                OnCollectionTilePointerPressed(button, tile, e);
                break;
        }
    }

    private void OnCollectionTilePointerPressed(Button button, LibraryTile tile, PointerPressedEventArgs e)
    {
        if (DataContext is not LibraryScreenViewModel viewModel || !viewModel.CollectionTiles.Contains(tile)
            || (e.Source as Visual)?.FindAncestorOfType<CheckBox>(includeSelf: true) is not null)
        {
            return;
        }

        button.Focus();

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        viewModel.ToggleMemberSelection(tile, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        e.Handled = true;
    }

    private void OnScreenCardKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (e.Handled)
        {
            return;
        }

        bool arrow = e.Key is Key.Left or Key.Right or Key.Up or Key.Down;
        if (e.Key == Key.Down && e.KeyModifiers == KeyModifiers.None && e.Source is Button stage && stage.Classes.Contains("clickCard")
            && stage.FindAncestorOfType<LibraryContinueStrip>() is not null)
        {
            FocusFirstGridItem();
            e.Handled = true;
            return;
        }

        if (e.Source is Button { DataContext: IssueListRow or SeriesCardSample } button && button.Classes.Contains("card"))
        {
            if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Enter)
            {
                OnCardKeyDown(button, e);
            }
            else if (arrow)
            {
                OnCardKeyDown(button, e);
                if (!e.Handled && e.KeyModifiers == KeyModifiers.None && e.Key == Key.Up && TryFocusStage())
                {
                    e.Handled = true;
                }

                if (!e.Handled && e.KeyModifiers == KeyModifiers.None)
                {
                    e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
                }
            }

            return;
        }

        if (arrow && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        }
    }

    private DispatcherTimer? _tooltipDelayTimer;

    private void OnCoverPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Border { DataContext: SeriesCardSample fanned })
        {
            fanned.IsFanned = true;
        }

        if (sender is not Border coverBorder || ResolvePeekRow(coverBorder.DataContext) is not { } row)
        {
            return;
        }

        bool isSelected = coverBorder.DataContext switch
        {
            IssueListRow r => r.IsSelected,
            SeriesCardSample c => c.IsSelected,
            _ => false,
        };

        if (!isSelected)
        {
            TryShowDogEarPeek(coverBorder, row);
        }

        ArmHoverTooltip(coverBorder, row);
    }

    private static IssueListRow? ResolvePeekRow(object? dataContext) => dataContext switch
    {
        IssueListRow row => row,
        SeriesCardSample card => card.RepresentativeRow,
        _ => null,
    };

    private void TryShowDogEarPeek(Border coverBorder, IssueListRow row)
    {
        if (!CosmeticThumbnailSettings.DogEarThumbnails || !row.DogEarEligible)
        {
            return;
        }

        var peekImage = FindDogEarPeekImage(coverBorder);
        if (peekImage is null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (coverBorder.IsPointerOver && ReferenceEquals(ResolvePeekRow(coverBorder.DataContext), row)
                    && FindDogEarPeekImage(coverBorder) is not null)
                {
                    TryShowDogEarPeek(coverBorder, row);
                }
            });
            return;
        }

        string stem = row.CoverKey;
        string filePath = row.FilePath!;

        var cached = DogEarThumbnailCache.TryGetCached(stem);
        if (cached is not null)
        {
            peekImage.Source = cached;
            peekImage.IsVisible = true;
            return;
        }

        Task.Run(() => DogEarThumbnailCache.Get(stem, filePath)).ContinueWith(
            t =>
            {
                var decoded = t.IsCompletedSuccessfully ? t.Result : null;
                if (decoded is null)
                {
                    return;
                }

                Dispatcher.UIThread.Post(() =>
                {
                    if (ResolvePeekRow(coverBorder.DataContext) is { } currentRow && currentRow.CoverKey == stem && coverBorder.IsPointerOver)
                    {
                        peekImage.Source = decoded;
                        peekImage.IsVisible = true;
                    }
                });
            },
            TaskScheduler.Default);
    }

    private void ArmHoverTooltip(Border coverBorder, IssueListRow row)
    {
        _tooltipDelayTimer?.Stop();

        if (!CosmeticThumbnailSettings.ShowToolTips)
        {
            return;
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (ResolvePeekRow(coverBorder.DataContext) == row && coverBorder.IsPointerOver)
            {
                ShowHoverTooltip(coverBorder, row);
            }
        };
        _tooltipDelayTimer = timer;
        timer.Start();
    }

    private void ShowHoverTooltip(Border coverBorder, IssueListRow row)
    {
        var series = coverBorder.DataContext as SeriesCardSample;
        IssueHoverContent.DataContext = row;
        IssueHoverContent.IsVisible = series is null;
        SeriesHoverContent.DataContext = series;
        SeriesHoverContent.IsVisible = series is not null;
        ComicHoverTooltipCard.DataContext = row;
        ComicHoverTooltipPopup.PlacementTarget = coverBorder;
        ComicHoverTooltipPopup.IsOpen = true;
        ComicHoverTooltipCard.Classes.Remove("open");
        ComicHoverTooltipCard.Classes.Add("open");
    }

    private void OnCoverPointerExited(object? sender, PointerEventArgs e)
    {
        _tooltipDelayTimer?.Stop();
        ComicHoverTooltipPopup.IsOpen = false;

        if (sender is not Border coverBorder)
        {
            return;
        }

        var peekImage = FindDogEarPeekImage(coverBorder);
        if (peekImage is not null)
        {
            peekImage.IsVisible = false;
        }
    }

    private void OnTileMoreClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Control { DataContext: { } target } || DataContext is not IContextMenuProvider provider)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (provider.BuildContextMenu(target) is { Count: > 0 } entries)
            {
                ContextMenuHost.ShowMenuAtPointer(this, entries);
            }
        });
    }

    private static Image? FindDogEarPeekImage(Border coverBorder) =>
        (coverBorder.Child as Grid)?.Children
            .Select(child => child is Controls.LazyPart part ? part.Child : child)
            .OfType<Image>()
            .FirstOrDefault(i => i.Name is "PanoramaDogEarImage" or "PosterDogEarImage"
                or "SeriesPanoramaDogEarImage" or "PosterSeriesDogEarImage");

    private void OnSeriesTilePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Button { DataContext: SeriesCardSample card } button || DataContext is not LibraryScreenViewModel viewModel)
        {
            return;
        }

        button.Focus();

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            return;
        }

        viewModel.ToggleSeriesSelection(card, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        e.Handled = true;
    }

    private void OnAlphabetIndexLetterClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string letter } || DataContext is not LibraryScreenViewModel vm)
        {
            return;
        }

        if (vm.IsGrouped)
        {
            ScrollToLetterGroup(letter, vm);
            return;
        }

        int index = vm.IsSeriesGranularity
            ? FindFirstIndexForLetter(vm.Covers, c => c.Name, letter)
            : FindFirstIndexForLetter(vm.IssueList.Rows, r => r.SeriesName, letter);
        if (index < 0)
        {
            return;
        }

        ScrollToIndex(index, vm);
    }

    private void ScrollToLetterGroup(string letter, LibraryScreenViewModel vm)
    {
        if (vm.ViewMode is LibraryViewMode.List or LibraryViewMode.DetailsTable)
        {
            var flat = vm.IsSeriesGranularity ? (IList<object>)vm.FlatCovers : vm.IssueList.FlatRows;
            for (int i = 0; i < flat.Count; i++)
            {
                if (flat[i] is GridSectionHeader header && header.Header == letter)
                {
                    ScrollToIndex(i, vm);
                    return;
                }
            }

            return;
        }

        var scrollViewer = GetGridScrollGeometry(vm.GridCoverFit, vm).ScrollViewer;
        foreach (var itemsControl in scrollViewer.GetVisualDescendants().OfType<ItemsControl>())
        {
            if (!itemsControl.IsEffectivelyVisible || itemsControl.ItemsSource is not System.Collections.IList groups || groups.Count == 0)
            {
                continue;
            }

            for (int i = 0; i < groups.Count; i++)
            {
                string? header = groups[i] switch
                {
                    SeriesCardGroup s => s.Header,
                    IssueListRowGroup r => r.Header,
                    _ => null,
                };
                if (header is null)
                {
                    break;
                }

                if (header == letter)
                {
                    itemsControl.ScrollIntoView(i);
                    return;
                }
            }
        }
    }

    private void ScrollToIndex(int index, LibraryScreenViewModel vm)
    {
        if (vm.ViewMode is LibraryViewMode.List or LibraryViewMode.DetailsTable)
        {
            var box = (vm.ViewMode, vm.IsSeriesGranularity) switch
            {
                (LibraryViewMode.List, false) => ListModeIssueBox,
                (LibraryViewMode.List, true) => ListModeSeriesBox,
                (LibraryViewMode.DetailsTable, false) => DetailsModeIssueBox,
                (LibraryViewMode.DetailsTable, true) => DetailsModeSeriesBox,
                _ => null,
            };
            box?.ScrollIntoView(index);
            return;
        }

        ScrollToIndexInGrid(vm.GridCoverFit, index, vm);
    }

    private (ScrollViewer ScrollViewer, double CardWidth, double CardHeight, double Margin) GetGridScrollGeometry(
        LibraryGridCoverFit coverFit, LibraryScreenViewModel vm) => coverFit switch
    {
        LibraryGridCoverFit.Panorama => (PanoramaScrollViewer, vm.PanoramaTileWidth, vm.PanoramaGridItemHeight, 10.0),
        LibraryGridCoverFit.Tiles => (TilesScrollViewer, vm.TilesCardWidth, vm.TilesCardHeight, 6.0),
        _ => (PosterGridScrollViewer, vm.PosterCardWidth, vm.PosterCardHeight, 20.0),
    };

    private void ScrollToIndexInGrid(LibraryGridCoverFit coverFit, int index, LibraryScreenViewModel vm)
    {
        var (scrollViewer, cardWidth, cardHeight, margin) = GetGridScrollGeometry(coverFit, vm);
        int itemsPerRow = Math.Max(1, (int)(scrollViewer.Bounds.Width / (cardWidth + margin)));
        int targetRow = index / itemsPerRow;
        double offsetY = ContinueStripHeight(scrollViewer) + (targetRow * (cardHeight + margin));

        scrollViewer.Offset = new Vector(scrollViewer.Offset.X, offsetY);
    }

    private static double ContinueStripHeight(ScrollViewer scrollViewer) =>
        scrollViewer.Content is Panel host && host.Children.OfType<LibraryContinueStrip>().FirstOrDefault() is { IsVisible: true } strip
            ? strip.Bounds.Height
            : 0;

    private int? _pendingGridScrollIndex;

    private void CaptureGridScrollPosition(LibraryGridCoverFit oldCoverFit, LibraryScreenViewModel vm)
    {
        if (vm.ViewMode != LibraryViewMode.PosterGrid)
        {
            return;
        }

        var (scrollViewer, cardWidth, cardHeight, margin) = GetGridScrollGeometry(oldCoverFit, vm);
        int itemsPerRow = Math.Max(1, (int)(scrollViewer.Bounds.Width / (cardWidth + margin)));
        int topRow = (int)Math.Max(0, (scrollViewer.Offset.Y - ContinueStripHeight(scrollViewer)) / (cardHeight + margin));
        _pendingGridScrollIndex = topRow * itemsPerRow;
    }

    private void RestoreGridScrollPosition(LibraryGridCoverFit newCoverFit, LibraryScreenViewModel vm)
    {
        if (_pendingGridScrollIndex is not { } index)
        {
            return;
        }

        _pendingGridScrollIndex = null;
        ScrollToIndexInGrid(newCoverFit, index, vm);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        bool enabled = (DataContext as LibraryScreenViewModel)?.DragDropImportEnabled == true;
        e.DragEffects = enabled && e.DataTransfer.Formats.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not LibraryScreenViewModel vm || !vm.DragDropImportEnabled)
        {
            return;
        }

        var paths = DragDropPaths.Extract(e);
        if (paths.Count > 0)
        {
            await vm.ImportDroppedPathsAsync(paths);
        }
    }

    private static int FindFirstIndexForLetter<T>(IReadOnlyList<T> items, Func<T, string> selectName, string letter)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (AlphabetIndexEntry.LetterFor(selectName(items[i])) == letter)
            {
                return i;
            }
        }

        return -1;
    }
}
