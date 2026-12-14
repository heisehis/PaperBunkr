using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Reader;

public sealed class ReaderScrubber : Control
{
    private const int Reach = 3;
    private const double CardWidth = 76;
    private const double CardHeight = 114;
    private const double CardGap = 8;
    private const double TickHeight = 8;
    private const double CurrentHeight = 20;
    private const double HoverHeight = 24;
    private const double MarkSize = 5;

    private readonly Popup _fan;
    private readonly Canvas _fanCanvas = new() { Height = CardHeight + 32, Width = (CardWidth + CardGap) * (Reach * 2 + 1) + 24 };
    private ReaderScreenViewModel? _viewModel;
    private int _hover = -1;
    private HashSet<int> _bookmarks = new();
    private HashSet<int> _notes = new();

    public ReaderScrubber()
    {
        Height = 40;
        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Hand);
        AutomationProperties.SetName(this, "Page");
        _fan = new Popup
        {
            Placement = PlacementMode.Top,
            PlacementTarget = this,
            IsLightDismissEnabled = false,
            IsHitTestVisible = false,
            Child = _fanCanvas,
        };
        LogicalChildren.Add(_fan);
        VisualChildren.Add(_fan);
    }

    internal int HoverPage => _hover;

    internal bool IsFanOpen => _fan.IsOpen;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel.Thumbnails.CollectionChanged -= OnThumbnailsChanged;
        }

        _viewModel = DataContext as ReaderScreenViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelChanged;
            _viewModel.Thumbnails.CollectionChanged += OnThumbnailsChanged;
        }

        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CloseFan();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ReaderScreenViewModel.CounterCurrentPage) or nameof(ReaderScreenViewModel.PageCount)
            or nameof(ReaderScreenViewModel.IsSpatialFlipped) or nameof(ReaderScreenViewModel.IsCurrentPageBookmarked)
            or nameof(ReaderScreenViewModel.HasCurrentNote))
        {
            Refresh();
        }
    }

    private void OnThumbnailsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        _bookmarks = _viewModel?.BookmarkedPageIndexes.ToHashSet() ?? new();
        _notes = _viewModel?.NotedPageIndexes.ToHashSet() ?? new();
        if (_viewModel is { PageCount: > 0 } vm)
        {
            AutomationProperties.SetHelpText(this, $"Page {vm.CurrentPageIndex + 1} of {vm.PageCount}");
        }

        InvalidateVisual();
    }

    private bool Mirrored => _viewModel?.IsSpatialFlipped == true;

    private int PageAt(double x)
    {
        int count = _viewModel?.PageCount ?? 0;
        if (count <= 0 || Bounds.Width <= 0)
        {
            return -1;
        }

        double fraction = Math.Clamp(x / Bounds.Width, 0, 0.999999);
        if (Mirrored)
        {
            fraction = 0.999999 - fraction;
        }

        return (int)(fraction * count);
    }

    private double CentreOf(int page)
    {
        int count = Math.Max(1, _viewModel?.PageCount ?? 1);
        double x = (page + 0.5) * Bounds.Width / count;
        return Mirrored ? Bounds.Width - x : x;
    }

    private IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : Brushes.Gray;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_viewModel is not { PageCount: > 0 } vm)
        {
            return;
        }

        int count = vm.PageCount;
        double slot = Bounds.Width / count;
        double gap = slot > 4 ? 2 : 0;
        var read = Brush("PbBadgeBrush");
        var current = Brush("PbAccentBrush");
        var unread = Brush("PbSurface3Brush");
        var hover = Brush("PbTextFaintBrush");
        var mark = Brush("PbTextBrush");
        for (int page = 0; page < count; page++)
        {
            double left = Mirrored ? Bounds.Width - (page + 1) * slot : page * slot;
            bool isCurrent = page == vm.CurrentPageIndex;
            double height = page == _hover ? HoverHeight : isCurrent ? CurrentHeight : TickHeight;
            var fill = isCurrent ? current : page == _hover ? hover : page < vm.CurrentPageIndex ? read : unread;
            var tick = new Rect(left, Bounds.Height - height - 4, Math.Max(slot - gap, 1), height);
            context.DrawRectangle(fill, null, new RoundedRect(tick, 2));
            if (_bookmarks.Contains(page))
            {
                context.DrawRectangle(mark, null, new Rect(left + (slot - MarkSize) / 2, 8, MarkSize, MarkSize));
            }

            if (_notes.Contains(page))
            {
                context.DrawRectangle(current, null, new Rect(left + (slot - MarkSize) / 2, 0, MarkSize, MarkSize));
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Hover(PageAt(e.GetPosition(this).X));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        CloseFan();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && PageAt(e.GetPosition(this).X) is var page and >= 0)
        {
            CloseFan();
            _viewModel?.JumpFromScrubber(page);
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Space)
        {
            _viewModel?.OpenGoToPageCommand.Execute(null);
            e.Handled = true;
        }
    }

    internal void Hover(int page)
    {
        if (page == _hover)
        {
            return;
        }

        _hover = page;
        InvalidateVisual();
        if (page < 0 || _viewModel is null)
        {
            CloseFan();
            return;
        }

        BuildFan(page);
        _fan.HorizontalOffset = Math.Clamp(CentreOf(page) - Bounds.Width / 2,
            -Math.Max(0, (Bounds.Width - _fanCanvas.Width) / 2), Math.Max(0, (Bounds.Width - _fanCanvas.Width) / 2));
        _fan.IsOpen = TopLevel.GetTopLevel(this) is not null;
    }

    internal void CloseFan()
    {
        _hover = -1;
        _fan.IsOpen = false;
        _fanCanvas.Children.Clear();
        InvalidateVisual();
    }

    private void BuildFan(int centre)
    {
        var vm = _viewModel!;
        _fanCanvas.Children.Clear();
        double middle = _fanCanvas.Width / 2;
        for (int offset = -Reach; offset <= Reach; offset++)
        {
            int page = centre + offset;
            if (page < 0 || page >= vm.PageCount)
            {
                continue;
            }

            int side = Mirrored ? -offset : offset;
            double scale = offset == 0 ? 1.2 : 1 - Math.Abs(offset) * 0.08;
            var image = page < vm.Thumbnails.Count ? vm.Thumbnails[page].CoverImage : null;
            var content = new Grid();
            content.Children.Add(new TextBlock
            {
                Text = (page + 1).ToString(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brush("PbTextMutedBrush"),
                FontSize = 15,
            });
            content.Children.Add(new Image { Source = image, Stretch = Stretch.UniformToFill });
            content.Children.Add(new Border
            {
                Classes = { "readerBadge" },
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock { Text = (page + 1).ToString() },
            });
            var card = new Border
            {
                Width = CardWidth,
                Height = CardHeight,
                ClipToBounds = true,
                Background = Brush("PbSurface2Brush"),
                BorderBrush = offset == 0 ? Brush("PbAccentBrush") : Brush("PbBorderBrush"),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Child = content,
                RenderTransformOrigin = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                RenderTransform = new TransformGroup
                {
                    Children =
                    {
                        new ScaleTransform(scale, scale),
                        new RotateTransform(side * 2.0),
                    },
                },
                ZIndex = Reach + 1 - Math.Abs(offset),
            };
            Canvas.SetLeft(card, middle + side * (CardWidth + CardGap) + (side == 0 ? 0 : Math.Sign(side) * 8) - CardWidth / 2);
            Canvas.SetTop(card, 24 + Math.Abs(offset) * 4);
            _fanCanvas.Children.Add(card);
        }
    }
}
