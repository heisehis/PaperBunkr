using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;
using System.Collections.Generic;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Views;

public partial class BooksScreen : UserControl
{
    private readonly TypeAheadSearch.Buffer _typeAheadBuffer = new();

    private readonly FocusReclaimer _focus;

    private ItemsControl? _lastCardList;
    private int _lastCardIndex;

    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    private bool RunListLayoutCommand(Func<BooksScreenViewModel, System.Windows.Input.ICommand> command)
    {
        if (DataContext is not BooksScreenViewModel vm)
        {
            return false;
        }

        command(vm).Execute(null);
        return true;
    }

    public BooksScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.Books, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.FocusSearch] = () => ScreenInput.FocusTextBox(this, "BooksSearchBox"),
            [InputActionIds.ListOptions] = () => RunListLayoutCommand(vm => vm.ListLayouts.ShowListOptionsCommand),
            [InputActionIds.SaveListLayout] = () => RunListLayoutCommand(vm => vm.ListLayouts.SaveLayoutAsCommand),
            [InputActionIds.EditListLayouts] = () => RunListLayoutCommand(vm => vm.ListLayouts.ShowEditLayoutsCommand),

            [InputActionIds.Refresh] = () => DataContext is BooksScreenViewModel vm && ScreenInput.Deferred(vm.LoadFromDatabase),
            [InputActionIds.BooksSelectAll] = () => DataContext is BooksScreenViewModel vm && ScreenInput.Deferred(() => vm.SelectAllVisibleCommand.Execute(null)),
            [InputActionIds.BooksTogglePreview] = () => DataContext is BooksScreenViewModel vm && ScreenInput.Deferred(() => vm.ToggleBookPreviewCommand.Execute(null)),
            [InputActionIds.BooksEditSelection] = () => DataContext is BooksScreenViewModel { HasSelection: true } vm && ScreenInput.Deferred(() => vm.EditSelectionCommand.Execute(null)),
            [InputActionIds.BooksDeleteSelection] = () => DataContext is BooksScreenViewModel { HasSelection: true } vm && ScreenInput.Deferred(() => vm.DeleteSelectionCommand.Execute(null)),
        });
        _focus = new FocusReclaimer(this, () => ActiveCardList() is not null, FocusFallback);
        KeyDown += (_, e) => e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
        DataContextChanged += OnDataContextChanged;
        AddHandler(GotFocusEvent, (_, _) =>
        {
            foreach (var list in CardLists())
            {
                if (VirtualizedFocus.FocusedIndex(list) is var index and >= 0)
                {
                    _lastCardList = list;
                    _lastCardIndex = index;
                    return;
                }
            }
        });
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _focus.Reclaim();
            }
        };

        ContentGrid.AddHandler(PointerPressedEvent, OnContentPointerPressed, RoutingStrategies.Tunnel);
        ContentGrid.AddHandler(TextInputEvent, OnContentTextInput, RoutingStrategies.Tunnel);
        ContentGrid.AddHandler(KeyDownEvent, OnContentKeyDownForBackspace, RoutingStrategies.Tunnel);

        ContentScroller.ScrollChanged += (_, _) => UpdatePinnedGroupHeader();
        ContentScroller.SizeChanged += (_, _) => ApplyWidthClasses(Bounds.Width);
        SizeChanged += (_, e) => ApplyWidthClasses(e.NewSize.Width);
    }

    public const double NarrowWidth = 1100;

    public const double CompactWidth = 900;

    private void ApplyWidthClasses(double width)
    {
        Classes.Set("narrow", width < NarrowWidth);
        double contentWidth = ContentScroller.Bounds.Width > 0 ? ContentScroller.Bounds.Width : width;
        Classes.Set("compact", contentWidth < CompactWidth);
    }

    private const double PinnedGroupHeaderHandOff = 44;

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

        if (PinnedGroupHeaderText.Text != pinned.Header)
        {
            PinnedGroupHeaderText.Text = pinned.Header;
        }

        if (PinnedGroupHeaderCount.Text != pinned.CountLabel)
        {
            PinnedGroupHeaderCount.Text = pinned.CountLabel;
        }

        PinnedGroupHeader.IsVisible = true;
    }

    private BookCardGroup? FindPinnedGroup()
    {
        if (ContentScroller.Offset.Y <= 0)
        {
            return null;
        }

        var groups = GroupedGrid.IsEffectivelyVisible ? GroupedGrid : GroupedShelf.IsEffectivelyVisible ? GroupedShelf : null;
        if (groups is null)
        {
            return null;
        }

        foreach (var container in groups.GetRealizedContainers())
        {
            if (container.DataContext is not BookCardGroup group || container.TranslatePoint(default, ContentScroller) is not { } top)
            {
                continue;
            }

            if (top.Y < 0 && top.Y + container.Bounds.Height > PinnedGroupHeaderHandOff)
            {
                return group;
            }
        }

        return null;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focus.Reclaim();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not BooksScreenViewModel vm)
        {
            return;
        }

        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(BooksScreenViewModel.IsGrouped) or nameof(BooksScreenViewModel.GroupField))
            {
                _focus.ReclaimIfFocusWithinOrNowhere();
            }
        };
        vm.Books.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
        vm.Groups.CollectionChanged += (_, _) => _focus.ReclaimIfFocusWithinOrNowhere();
    }

    private System.Collections.Generic.IEnumerable<ItemsControl> CardLists() =>
        this.GetVisualDescendants().OfType<ItemsControl>()
            .Where(l => l.IsEffectivelyVisible && l.ItemCount > 0 && l.Items[0] is BookCardSample && !ReferenceEquals(l, NightstandList) && !l.Classes.Contains("fan"));

    private ItemsControl? ActiveCardList() => CardLists().FirstOrDefault();

    private void FocusFallback()
    {
        var remembered = _lastCardList is { } last && CardLists().Contains(last) ? last : null;
        var list = remembered ?? ActiveCardList();
        if (list is not null)
        {
            VirtualizedFocus.FocusIndex(list, remembered is null ? 0 : _lastCardIndex, 1);
        }
    }

    private bool HandleTypeAhead(char typedChar, object? source)
    {
        if (DataContext is not BooksScreenViewModel vm || source is not Control control ||
            control.FindAncestorOfType<ItemsControl>() is not { } itemsControl)
        {
            return false;
        }

        return TypeAheadSearch.TryHandleTextInput<BookCardSample>(
            _typeAheadBuffer, typedChar, itemsControl, card => card.Title,
            () => vm.ClearSelectionCommand.Execute(null));
    }

    private void OnContentTextInput(object? sender, TextInputEventArgs e)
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

    private void OnContentKeyDownForBackspace(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None && e.Source is not TextBox && HandleTypeAhead('\b', e.Source))
        {
            e.Handled = true;
        }
    }

    private void OnContentPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is BooksScreenViewModel vm)
        {
            vm.SetShiftHeld(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        }
    }

    private void OnAlphabetIndexLetterClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string letter } || DataContext is not BooksScreenViewModel vm)
        {
            return;
        }

        if (vm.IsGrouped)
        {
            int group = Services.BooksAlphabet.FirstGroupIndex(vm.Groups, letter);
            if (group >= 0)
            {
                (vm.IsGridView ? GroupedGrid : GroupedShelf).ContainerFromIndex(group)?.BringIntoView();
            }

            return;
        }

        int book = Services.BooksAlphabet.FirstBookIndex(vm.Books, vm.SortField, letter);
        if (book >= 0)
        {
            (vm.IsGridView ? FlatGrid : FlatShelf).ScrollIntoView(book);
        }
    }

    private void OnCardKeyDown(object? sender, KeyEventArgs e)
    {
        var button = sender as Button
            ?? (sender as Control)?.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("card"));
        if (button is not { DataContext: not null } || button.FindAncestorOfType<ItemsControl>() is not { } itemsControl)
        {
            return;
        }

        Action<object>? extendSelection = null;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && DataContext is BooksScreenViewModel vm)
        {
            extendSelection = target =>
            {
                if (target is BookCardSample card)
                {
                    vm.ToggleBookSelection(card, isShiftHeld: true);
                }
            };
        }

        if (GridKeyboardNavigation.TryHandleArrowKey(itemsControl, button, e.Key, extendSelection))
        {
            e.Handled = true;
        }
    }
}
