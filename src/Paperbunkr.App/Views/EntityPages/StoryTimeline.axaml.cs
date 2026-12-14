using System;
using System.Collections;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels.EntityPages;

namespace Paperbunkr.App.Views.EntityPages;

public partial class StoryTimeline : UserControl
{
    public static readonly StyledProperty<IEnumerable?> ItemsProperty =
        AvaloniaProperty.Register<StoryTimeline, IEnumerable?>(nameof(Items));

    private int? _anchor;
    private double _placed;

    public StoryTimeline()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWalk, RoutingStrategies.Tunnel);
    }

    public IEnumerable? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsProperty) Dispatcher.UIThread.Post(ShowUpNext, DispatcherPriority.Loaded);
    }

    private void ShowUpNext()
    {
        var years = Items?.OfType<TimelineYear>().ToList();
        if (years is null || years.Count == 0)
        {
            _anchor = null;
            _placed = 0;
            Scroller.Offset = default;
            return;
        }

        int index = years.FindIndex(y => y.Covers.Any(c => c.IsNext));
        if (index < 0) index = years.FindIndex(y => y.Covers.Count > 0);
        if (index < 0) return;
        int anchor = (years[index].Covers.FirstOrDefault(c => c.IsNext) ?? years[index].Covers[0]).IssueId;
        if (anchor == _anchor && Math.Abs(Scroller.Offset.X - _placed) > 1) return;
        _anchor = anchor;
        Years.ScrollIntoView(index);
        UpdateLayout();
        if (Years.ContainerFromIndex(index) is not { } column) return;
        Scroller.Offset = new Vector(Math.Clamp(column.Bounds.X - 64, 0, Math.Max(0, Scroller.Extent.Width - Scroller.Viewport.Width)), 0);
        _placed = Scroller.Offset.X;
    }

    private void OnWalk(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right) || e.KeyModifiers != KeyModifiers.None) return;
        var stops = this.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && (b.Classes.Contains("timelineCover") || b.Classes.Contains("timelineMissing"))).ToList();
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Button;
        int index = focused is null ? -1 : stops.IndexOf(focused);
        if (index < 0) return;
        int target = index + (e.Key == Key.Right ? 1 : -1);
        if (target >= 0 && target < stops.Count)
        {
            stops[target].Focus(NavigationMethod.Directional);
            stops[target].BringIntoView();
        }

        e.Handled = true;
    }
}
