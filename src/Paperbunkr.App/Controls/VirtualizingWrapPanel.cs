using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public class VirtualizingWrapPanel : VirtualizingPanel
{
    public static readonly StyledProperty<double> ItemWidthProperty =
        AvaloniaProperty.Register<VirtualizingWrapPanel, double>(nameof(ItemWidth));

    public static readonly StyledProperty<double> ItemHeightProperty =
        AvaloniaProperty.Register<VirtualizingWrapPanel, double>(nameof(ItemHeight));

    public static readonly StyledProperty<double> ItemSpacingProperty =
        AvaloniaProperty.Register<VirtualizingWrapPanel, double>(nameof(ItemSpacing));

    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<VirtualizingWrapPanel, double>(nameof(LineSpacing));

    public static readonly StyledProperty<double> PrefetchDecodeWidthProperty =
        AvaloniaProperty.Register<VirtualizingWrapPanel, double>(nameof(PrefetchDecodeWidth));

    public double PrefetchDecodeWidth
    {
        get => GetValue(PrefetchDecodeWidthProperty);
        set => SetValue(PrefetchDecodeWidthProperty, value);
    }

    private int _previousFirstIndex = -1;
    private int _previousDirection;

    private static readonly AttachedProperty<object?> RecycleKeyProperty =
        AvaloniaProperty.RegisterAttached<VirtualizingWrapPanel, Control, object?>("RecycleKey");

    private static readonly AttachedProperty<int> ItemIndexProperty =
        AvaloniaProperty.RegisterAttached<VirtualizingWrapPanel, Control, int>("ItemIndex", -1);

    private readonly Dictionary<int, Control> _realizedByIndex = new();
    private readonly Dictionary<object, Stack<Control>> _recyclePool = new();
    private readonly List<int> _staleScratch = new();
    private Rect _viewport;
    private int _itemsPerRow = 1;
    private int _totalRows;

    private WrapGridLayout _layout;
    private int _layoutItemCount = -1;
    private RealizedRange _realizedRange = new(-1, -1);

    static VirtualizingWrapPanel()
    {
        AffectsMeasure<VirtualizingWrapPanel>(ItemWidthProperty, ItemHeightProperty, ItemSpacingProperty, LineSpacingProperty);
    }

    public VirtualizingWrapPanel()
    {
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    public double ItemWidth
    {
        get => GetValue(ItemWidthProperty);
        set => SetValue(ItemWidthProperty, value);
    }

    public double ItemHeight
    {
        get => GetValue(ItemHeightProperty);
        set => SetValue(ItemHeightProperty, value);
    }

    public double ItemSpacing
    {
        get => GetValue(ItemSpacingProperty);
        set => SetValue(ItemSpacingProperty, value);
    }

    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Paperbunkr.App.Services.CoverPipelineStats.PanelMeasured();
        double itemWidth = ItemWidth;
        double itemHeight = ItemHeight;
        double spacing = ItemSpacing;
        double lineSpacing = LineSpacing;
        int count = Items.Count;

        var layout = VirtualizingWrapGridMath.ComputeLayout(count, availableSize.Width, itemWidth, itemHeight, spacing, lineSpacing);
        _itemsPerRow = layout.ItemsPerRow;
        _totalRows = layout.TotalRows;
        _layout = layout;
        _layoutItemCount = count;

        if (layout.TotalRows == 0)
        {
            DerealizeAll();
            return default;
        }

        RealizeViewportRange(count, layout, itemHeight, lineSpacing);

        foreach (var element in _realizedByIndex.Values)
        {
            element.Measure(new Size(itemWidth, itemHeight));
        }

        return new Size(availableSize.Width, layout.TotalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double itemWidth = ItemWidth;
        double itemHeight = ItemHeight;
        double spacing = ItemSpacing;
        double lineSpacing = LineSpacing;

        foreach (var (index, element) in _realizedByIndex)
        {
            int row = index / _itemsPerRow;
            int col = index % _itemsPerRow;
            double x = col * (itemWidth + spacing);
            double y = row * (itemHeight + lineSpacing);
            element.Arrange(new Rect(x, y, itemWidth, itemHeight));
        }

        return finalSize;
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e)
    {
        DerealizeAll();
        InvalidateMeasure();
    }

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        int count = Items.Count;
        if (count == 0 || _itemsPerRow <= 0)
        {
            return null;
        }

        var fromControl = from as Control;
        int fromIndex = fromControl is not null ? IndexFromContainer(fromControl) : -1;
        int toIndex = fromIndex;

        switch (direction)
        {
            case NavigationDirection.First:
                toIndex = 0;
                break;
            case NavigationDirection.Last:
                toIndex = count - 1;
                break;
            case NavigationDirection.Next:
                toIndex = fromIndex + 1;
                break;
            case NavigationDirection.Previous:
                toIndex = fromIndex - 1;
                break;
            case NavigationDirection.Left:
                toIndex = fromIndex - 1;
                break;
            case NavigationDirection.Right:
                toIndex = fromIndex + 1;
                break;
            case NavigationDirection.Up:
                toIndex = fromIndex - _itemsPerRow;
                break;
            case NavigationDirection.Down:
                toIndex = fromIndex + _itemsPerRow;
                break;
            default:
                return null;
        }

        if (fromIndex == toIndex)
        {
            return from;
        }

        if (wrap)
        {
            if (toIndex < 0) toIndex = count - 1;
            else if (toIndex >= count) toIndex = 0;
        }
        else if (toIndex < 0 || toIndex >= count)
        {
            return null;
        }

        return ScrollIntoView(toIndex);
    }

    protected override IEnumerable<Control>? GetRealizedContainers() => _realizedByIndex.Values;

    protected override Control? ContainerFromIndex(int index) =>
        _realizedByIndex.TryGetValue(index, out var element) ? element : null;

    protected override int IndexFromContainer(Control container)
    {
        for (Control? current = container; current is not null; current = current.GetVisualParent() as Control)
        {
            if (current.IsSet(ItemIndexProperty))
            {
                return current.GetValue(ItemIndexProperty);
            }

            if (ReferenceEquals(current, this))
            {
                break;
            }
        }

        return -1;
    }

    public Control? ScrollToIndex(int index) => ScrollIntoView(index);

    protected override Control? ScrollIntoView(int index)
    {
        var items = Items;
        if (index < 0 || index >= items.Count || _itemsPerRow <= 0)
        {
            return null;
        }

        if (ContainerFromIndex(index) is { } existing)
        {
            existing.BringIntoView();
            return existing;
        }

        var element = GetOrCreateElement(items, index);
        double rowStride = ItemHeight + LineSpacing;
        int row = index / _itemsPerRow;
        int col = index % _itemsPerRow;
        element.Measure(new Size(ItemWidth, ItemHeight));
        element.Arrange(new Rect(col * (ItemWidth + ItemSpacing), row * rowStride, ItemWidth, ItemHeight));
        element.BringIntoView();
        return element;
    }

    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        var oldViewport = _viewport;
        _viewport = e.EffectiveViewport.Intersect(new Rect(Bounds.Size));

        if (!MathUtilitiesAreClose(oldViewport.Top, _viewport.Top) || !MathUtilitiesAreClose(oldViewport.Bottom, _viewport.Bottom))
        {
            if (_layoutItemCount >= 0 && WantedRangeEqualsRealized())
            {
                return;
            }

            InvalidateMeasure();
        }
    }

    private bool WantedRangeEqualsRealized() =>
        ComputeWantedRange(_layoutItemCount, _layout, ItemHeight, LineSpacing) == _realizedRange;

    private RealizedRange ComputeWantedRange(int count, WrapGridLayout layout, double itemHeight, double lineSpacing) =>
        VirtualizingWrapGridMath.ComputeRealizedRange(
            count, layout, _viewport.Top, _viewport.Bottom, itemHeight, lineSpacing,
            VirtualizingWrapGridMath.ComputeBufferRows(_viewport.Height, itemHeight, lineSpacing));

    private static bool MathUtilitiesAreClose(double a, double b) => Math.Abs(a - b) < 0.5;

    private void RealizeViewportRange(int count, WrapGridLayout layout, double itemHeight, double lineSpacing)
    {
        var range = ComputeWantedRange(count, layout, itemHeight, lineSpacing);

        if (range.IsEmpty)
        {
            DerealizeAll();
            return;
        }

        _realizedRange = range;
        var items = Items;

        bool changed = false;

        _staleScratch.Clear();
        foreach (int realizedIndex in _realizedByIndex.Keys)
        {
            if (realizedIndex < range.FirstIndex || realizedIndex > range.LastIndex)
            {
                _staleScratch.Add(realizedIndex);
            }
        }

        foreach (int staleIndex in _staleScratch)
        {
            RecycleElement(_realizedByIndex[staleIndex], staleIndex);
            _realizedByIndex.Remove(staleIndex);
            changed = true;
        }

        for (int i = range.FirstIndex; i <= range.LastIndex; i++)
        {
            if (!_realizedByIndex.ContainsKey(i))
            {
                _realizedByIndex[i] = GetOrCreateElement(items, i);
                changed = true;
            }
        }

        if (changed)
        {
            Paperbunkr.App.Services.CoverPipelineStats.PanelRealizeChanged();
            PrefetchBeyond(range);
        }
    }

    private void PrefetchBeyond(RealizedRange range)
    {
        double decodeWidth = PrefetchDecodeWidth;
        if (decodeWidth <= 0)
        {
            return;
        }

        int direction = _previousFirstIndex < 0 ? 0 : Math.Sign(range.FirstIndex - _previousFirstIndex);
        if (Paperbunkr.App.Services.CoverPrefetcher.ShouldDropPending(
                _previousDirection, direction, _previousFirstIndex, range.FirstIndex, range.LastIndex - range.FirstIndex + 1))
        {
            Paperbunkr.App.Services.CoverDecodeQueue.Shared.ClearPrefetch();
        }

        double rowStride = ItemHeight + LineSpacing;
        int visibleRows = rowStride > 0 ? Math.Max(1, (int)Math.Ceiling(_viewport.Height / rowStride)) : 1;
        var items = Items;
        var indexes = Paperbunkr.App.Services.CoverPrefetcher.ComputeIndexes(
            items.Count, range.FirstIndex, range.LastIndex, direction, _itemsPerRow, visibleRows);
        Paperbunkr.App.Services.CoverPrefetcher.Prefetch(items, indexes, decodeWidth, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0);

        if (direction != 0)
        {
            _previousDirection = direction;
        }

        _previousFirstIndex = range.FirstIndex;
    }

    private void DerealizeAll()
    {
        _previousFirstIndex = -1;
        _previousDirection = 0;
        foreach (var (index, element) in _realizedByIndex.ToList())
        {
            RecycleElement(element, index, keepContent: false);
        }

        _realizedByIndex.Clear();
        _realizedRange = new RealizedRange(-1, -1);
    }

    private Control GetOrCreateElement(IReadOnlyList<object?> items, int index)
    {
        if (_realizedByIndex.TryGetValue(index, out var existing))
        {
            return existing;
        }

        var generator = ItemContainerGenerator!;
        object? item = items[index];

        if (!generator.NeedsContainer(item, index, out object? recycleKey))
        {
            var ownContainer = (Control)item!;
            generator.PrepareItemContainer(ownContainer, item, index);
            AddInternalChild(ownContainer);
            ownContainer.SetValue(ItemIndexProperty, index);
            generator.ItemContainerPrepared(ownContainer, item, index);
            return ownContainer;
        }

        if (recycleKey is not null && _recyclePool.TryGetValue(recycleKey, out var pool) && pool.Count > 0)
        {
            var recycled = pool.Pop();
            if (recycled is ContentPresenter { Content: not null } kept && !ReferenceEquals(kept.Content, item))
            {
                kept.SetCurrentValue(ContentPresenter.ContentProperty, item);
            }

            recycled.SetCurrentValue(Visual.IsVisibleProperty, true);
            recycled.SetValue(ItemIndexProperty, index);
            generator.PrepareItemContainer(recycled, item, index);
            generator.ItemContainerPrepared(recycled, item, index);
            return recycled;
        }

        var container = generator.CreateContainer(item, index, recycleKey);
        container.SetValue(RecycleKeyProperty, recycleKey);
        container.SetValue(ItemIndexProperty, index);
        generator.PrepareItemContainer(container, item, index);
        AddInternalChild(container);
        generator.ItemContainerPrepared(container, item, index);
        return container;
    }

    private void RecycleElement(Control element, int index, bool keepContent = true)
    {
        var generator = ItemContainerGenerator!;
        object? recycleKey = element.GetValue(RecycleKeyProperty);

        if (recycleKey is null)
        {
            element.SetCurrentValue(Visual.IsVisibleProperty, false);
            return;
        }

        if (!keepContent || element is not ContentPresenter || element.IsKeyboardFocusWithin)
        {
            generator.ClearItemContainer(element);
        }

        if (!_recyclePool.TryGetValue(recycleKey, out var pool))
        {
            pool = new Stack<Control>();
            _recyclePool[recycleKey] = pool;
        }

        pool.Push(element);
        element.SetCurrentValue(Visual.IsVisibleProperty, false);
    }
}
