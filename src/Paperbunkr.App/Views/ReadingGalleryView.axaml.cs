using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentIcons.Common;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class ReadingGalleryView : UserControl
{
    public static readonly IValueConverter TileGlyph = new FuncValueConverter<bool, Symbol>(isFolder => isFolder ? Symbol.Folder : Symbol.TextBulletListSquare);

    public const double MinCardWidth = 300;

    public const double CardGap = 12;

    public int ListColumns { get; private set; } = 1;

    public int FolderColumns { get; private set; } = 1;

    public static (int Columns, double Cell) Layout(double available)
    {
        int columns = Math.Max(1, (int)Math.Floor(available / (MinCardWidth + CardGap)));
        return (columns, available > 0 ? available / columns : MinCardWidth + CardGap);
    }

    public static (int Columns, double Cell) FolderLayout(double available)
    {
        int columns = Layout(available).Columns;
        columns = columns == 1 ? 1 : columns + 1;
        return (columns, available > 0 ? available / columns : MinCardWidth + CardGap);
    }

    private static readonly DataFormat<ReadingGalleryTile> DragFormat = DataFormat.CreateInProcessFormat<ReadingGalleryTile>("paperbunkr-reading-gallery-tile");
    private const double DragThreshold = 6;

    private Point? _pressPoint;
    private PointerPressedEventArgs? _pressArgs;
    private ReadingGalleryTile? _pressTile;
    private bool _dragging;
    private Border? _feedbackHost;

    private readonly FocusReclaimer _focus;

    static ReadingGalleryView()
    {
        IsVisibleProperty.Changed.AddClassHandler<TextBox>((box, _) =>
        {
            if (box.IsVisible && box.Classes.Contains("rlRename"))
            {
                Dispatcher.UIThread.Post(() =>
                {
                    box.Focus();
                    box.SelectAll();
                });
            }
        });
    }

    public ReadingGalleryView()
    {
        InitializeComponent();
        HelpShell.CloseCommand = new CommunityToolkit.Mvvm.Input.RelayCommand(() => HelpShell.IsOpen = false);
        foreach (var popup in new[] { ViewPopup, ImportPopup, MorePopup, TagsPopup })
        {
            popup.Child?.AddHandler(Button.ClickEvent, (_, e) =>
            {
                if (e.Source is Button { } button && button.Classes.Contains("menuRow"))
                {
                    Dispatcher.UIThread.Post(() => popup.IsOpen = false);
                }
            }, RoutingStrategies.Bubble, handledEventsToo: true);
        }

        Root.PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty)
            {
                Root.Classes.Set("narrow", Root.Bounds.Width < 1180);
            }
        };
        TileGrid.LayoutUpdated += (_, _) => AttachHeadings();
        StageDots.AttachedToVisualTree += (_, _) => StageDrift.Start(StageDots);
        _focus = new FocusReclaimer(this, () => Vm is { } vm && vm.Tiles.Count > 0,
            () => ReadingListKeyboard.FocusIndex(TileGrid, _lastTileIndex ?? 0, 1));
        TileGrid.AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        TileGrid.AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        TileGrid.AddHandler(PointerReleasedEvent, (_, _) => ResetPress(), RoutingStrategies.Tunnel, handledEventsToo: true);
        Scroller.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        Scroller.AddHandler(DragDrop.DragLeaveEvent, (_, _) => ClearFeedback());
        Scroller.AddHandler(DragDrop.DropEvent, OnDrop);
        GalleryContent.PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty)
            {
                ListColumns = Layout(GalleryContent.Bounds.Width).Columns;
                FolderColumns = FolderLayout(GalleryContent.Bounds.Width).Columns;
            }
        };
        TagScroller.AddHandler(PointerWheelChangedEvent, (_, e) =>
        {
            double step = Math.Abs(e.Delta.X) > Math.Abs(e.Delta.Y) ? e.Delta.X : e.Delta.Y;
            double max = Math.Max(0, TagScroller.Extent.Width - TagScroller.Viewport.Width);
            if (step != 0 && max > 0)
            {
                TagScroller.Offset = TagScroller.Offset.WithX(Math.Clamp(TagScroller.Offset.X - step * 48, 0, max));
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        TileGrid.AddHandler(KeyDownEvent, OnRenameKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnNavigationKeyDown, RoutingStrategies.Tunnel);
        TileGrid.AddHandler(LostFocusEvent, OnRenameLostFocus);
        TileGrid.AddHandler(GotFocusEvent, (_, _) =>
        {
            if (ReadingListKeyboard.FocusedIndex(TileGrid) is var index and >= 0)
            {
                _lastTileIndex = index;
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

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focus.Reclaim();
    }

    private int? _lastTileIndex;

    private ObservableCollection<ReadingGalleryTile>? _subscribedTiles;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_subscribedTiles is not null)
        {
            _subscribedTiles.CollectionChanged -= OnTilesChanged;
        }

        _subscribedTiles = Vm?.Tiles;
        if (_subscribedTiles is not null)
        {
            _subscribedTiles.CollectionChanged += OnTilesChanged;
        }
    }

    private void OnTilesChanged(object? sender, NotifyCollectionChangedEventArgs e) => _focus.Reclaim();

    private ReadingGalleryViewModel? Vm => DataContext as ReadingGalleryViewModel;

    private ReadingTileWrapPanel? _headingPanel;

    private void AttachHeadings()
    {
        if (TileGrid.ItemsPanelRoot is not ReadingTileWrapPanel panel || ReferenceEquals(panel, _headingPanel))
        {
            return;
        }

        _headingPanel = panel;
        panel.HeadingsChanged += (_, _) => PlaceHeadings(panel);
        PlaceHeadings(panel);
    }

    private void PlaceHeadings(ReadingTileWrapPanel panel)
    {
        FolderHeading.IsVisible = panel.FolderHeadingY >= 0;
        FolderHeading.Margin = new Thickness(0, Math.Max(0, panel.FolderHeadingY), 0, 0);
        ListHeading.Margin = new Thickness(0, Math.Max(0, panel.ListHeadingY), 0, 0);
    }

    private void OnMenuButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && this.FindControl<Popup>(name) is { } popup)
        {
            popup.IsOpen = !popup.IsOpen;
        }
    }

    private void OnCommandBoxClick(object? sender, RoutedEventArgs e) => Vm?.CommandBoxRequested?.Invoke();

    private void OnHelpClick(object? sender, RoutedEventArgs e) => HelpShell.IsOpen = true;

    private void OnHelpDoneClick(object? sender, RoutedEventArgs e) => HelpShell.IsOpen = false;

    private static Border? HostAt(object? source) =>
        source is Visual visual
            ? visual.GetSelfAndVisualAncestors().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("rlTileHost"))
            : null;

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(TileGrid).Properties.IsLeftButtonPressed || e.Source is TextBox
            || HostAt(e.Source)?.DataContext is not ReadingGalleryTile { IsRenaming: false } tile)
        {
            _pressTile = null;
            return;
        }

        _pressTile = tile;
        _pressPoint = e.GetPosition(TileGrid);
        _pressArgs = e;
    }

    private async void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragging || _pressPoint is not Point start || _pressTile is not { } tile || _pressArgs is not { } pressed)
        {
            return;
        }

        var delta = e.GetPosition(TileGrid) - start;
        if (Math.Abs(delta.X) < DragThreshold && Math.Abs(delta.Y) < DragThreshold)
        {
            return;
        }

        _dragging = true;
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DragFormat, tile));
            await DragDrop.DoDragDropAsync(pressed, data, DragDropEffects.Move);
        }
        finally
        {
            _dragging = false;
            ClearFeedback();
            ResetPress();
        }
    }

    private void ResetPress()
    {
        if (!_dragging)
        {
            _pressPoint = null;
            _pressTile = null;
            _pressArgs = null;
        }
    }

    private static SidebarDropZone ZoneFor(Border host, ReadingGalleryTile target, DragEventArgs e)
    {
        double x = e.GetPosition(host).X;
        double w = Math.Max(1, host.Bounds.Width);
        if (!target.IsFolder)
        {
            return x < w / 2 ? SidebarDropZone.Before : SidebarDropZone.After;
        }

        return x < w / 3 ? SidebarDropZone.Before : x > w * 2 / 3 ? SidebarDropZone.After : SidebarDropZone.Into;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Formats.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
            return;
        }

        if (!e.DataTransfer.Formats.Contains(DragFormat))
        {
            return;
        }

        e.Handled = true;
        if (Vm is not { } vm || e.DataTransfer.TryGetValue(DragFormat) is not { } source || HostAt(e.Source) is not { DataContext: ReadingGalleryTile target } host)
        {
            e.DragEffects = DragDropEffects.None;
            ClearFeedback();
            return;
        }

        var zone = ZoneFor(host, target, e);
        bool ok = vm.CanDrop(source, target, zone);
        e.DragEffects = ok ? DragDropEffects.Move : DragDropEffects.None;
        ShowFeedback(ok ? host : null, zone);
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        ClearFeedback();
        if (Vm is not { } vm)
        {
            return;
        }

        if (e.DataTransfer.Formats.Contains(DataFormat.File))
        {
            e.Handled = true;
            foreach (var path in DragDropPaths.Extract(e).Where(Directory.Exists))
            {
                await vm.ImportFolderTreeAsync(path);
            }

            return;
        }

        if (e.DataTransfer.TryGetValue(DragFormat) is { } source && HostAt(e.Source) is { DataContext: ReadingGalleryTile target } host)
        {
            e.Handled = true;
            vm.ApplyDrop(source, target, ZoneFor(host, target, e));
        }
    }

    private void ShowFeedback(Border? host, SidebarDropZone zone)
    {
        if (!ReferenceEquals(host, _feedbackHost))
        {
            ClearFeedback();
        }

        _feedbackHost = host;
        if (host is null)
        {
            return;
        }

        host.Classes.Set("dropInto", zone == SidebarDropZone.Into);
        foreach (var bar in host.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("rlDropBar")))
        {
            bar.IsVisible = (zone == SidebarDropZone.Before && bar.Classes.Contains("dropBefore"))
                            || (zone == SidebarDropZone.After && bar.Classes.Contains("dropAfter"));
        }
    }

    private void ClearFeedback()
    {
        if (_feedbackHost is { } host)
        {
            host.Classes.Set("dropInto", false);
            foreach (var bar in host.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("rlDropBar")))
            {
                bar.IsVisible = false;
            }
        }

        _feedbackHost = null;
    }

    private void OnNavigationKeyDown(object? sender, KeyEventArgs e)
    {
        if (Vm is not { } vm || e.Handled || e.Source is TextBox)
        {
            return;
        }

        if ((e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None) || (e.Key == Key.Up && e.KeyModifiers == KeyModifiers.Alt))
        {
            if (vm.Breadcrumb.Count > 1)
            {
                vm.OpenCrumbCommand.Execute(vm.Breadcrumb[^2]);
                ReadingListKeyboard.FocusIndex(TileGrid, 0, 1);
                e.Handled = true;
            }

            return;
        }

        int index = ReadingListKeyboard.FocusedIndex(TileGrid);
        if (index >= 0 && index < vm.Tiles.Count && e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key == Key.F2)
            {
                vm.BeginRenameCommand.Execute(vm.Tiles[index]);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Delete)
            {
                vm.DeleteTileCommand.Execute(vm.Tiles[index]);
                e.Handled = true;
                return;
            }
        }

        if (index < 0)
        {
            if (FocusReclaimer.TryMoveDirectionally(this, e))
            {
                e.Handled = true;
            }

            return;
        }

        int columns = Math.Max(1, ListColumns);
        int folders = vm.Tiles.TakeWhile(t => t.IsFolder).Count();
        if (e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key is Key.Up or Key.Down)
            {
                var (target, leaves) = ReadingGalleryNavigation.Vertical(e.Key == Key.Down, index, folders, vm.Tiles.Count, FolderColumns, columns);
                if (target is { } to)
                {
                    ReadingListKeyboard.FocusIndex(TileGrid, to, e.Key == Key.Down ? 1 : -1);
                    e.Handled = true;
                }
                else if (leaves)
                {
                    e.Handled = FocusReclaimer.TryMoveDirectionally(this, e);
                }
                else
                {
                    e.Handled = true;
                }

                return;
            }

            if (e.Key == Key.Left && ReadingGalleryNavigation.IsFirstColumn(index, folders, FolderColumns, columns))
            {
                return;
            }
        }

        if (ReadingListKeyboard.HandleNavigationKey(TileGrid, e, columns, 0)
            || (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Left or Key.Right))
        {
            e.Handled = true;
        }
    }

    private void OnRenameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is not TextBox box || !box.Classes.Contains("rlRename") || box.DataContext is not ReadingGalleryTile tile || Vm is not { } vm)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            vm.CommitRenameCommand.Execute(tile);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            vm.CancelRenameCommand.Execute(tile);
            e.Handled = true;
        }
    }

    private void OnRenameLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is TextBox box && box.Classes.Contains("rlRename") && box.DataContext is ReadingGalleryTile { IsRenaming: true } tile)
        {
            Vm?.CommitRenameCommand.Execute(tile);
        }
    }
}
