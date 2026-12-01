using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Paperbunkr.App.Controls;

public class VirtualList : UserControl
{
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<VirtualList, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<IDataTemplate?> ItemTemplateProperty =
        AvaloniaProperty.Register<VirtualList, IDataTemplate?>(nameof(ItemTemplate));

    public static readonly StyledProperty<double> MaxListHeightProperty =
        AvaloniaProperty.Register<VirtualList, double>(nameof(MaxListHeight), DefaultMaxListHeight);

    public const double DefaultMaxListHeight = 420;

    private readonly ScrollViewer _scroller;
    private readonly ItemsControl _items;

    static VirtualList()
    {
        ItemsSourceProperty.Changed.AddClassHandler<VirtualList>((list, e) => list._items.ItemsSource = e.NewValue as IEnumerable);
        ItemTemplateProperty.Changed.AddClassHandler<VirtualList>((list, e) => list._items.ItemTemplate = e.NewValue as IDataTemplate);
        MaxListHeightProperty.Changed.AddClassHandler<VirtualList>((list, e) => list._scroller.MaxHeight = (double)e.NewValue!);
    }

    public VirtualList()
    {
        _items = new ItemsControl
        {
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
        };
        _scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            MaxHeight = DefaultMaxListHeight,
            Content = _items,
        };
        Content = _scroller;
    }

    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public IDataTemplate? ItemTemplate
    {
        get => GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }

    public double MaxListHeight
    {
        get => GetValue(MaxListHeightProperty);
        set => SetValue(MaxListHeightProperty, value);
    }
}
