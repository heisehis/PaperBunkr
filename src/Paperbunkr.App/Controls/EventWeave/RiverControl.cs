using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Paperbunkr.App.Controls.EventMap;
using Paperbunkr.App.Services.ContinuityScreen;

namespace Paperbunkr.App.Controls.EventWeave;

public sealed record RiverBridge(int EventId, string Name, int Year, double Progress, int ColorIndex, int FirstLane, int LastLane);

public static class RiverLayout
{
    public const int MaxLanes = 8;

    public static IReadOnlyList<ContinuityRun> Lanes(ContinuityShelfItem continuity) =>
        continuity.Runs
            .OrderByDescending(r => continuity.Events.Count(e => e.Nodes.Any(n => n.SeriesId == r.SeriesId)))
            .Take(MaxLanes)
            .ToList();

    public static (int Low, int High) Years(IReadOnlyList<ContinuityRun> lanes, IReadOnlyList<EventShelfItem> events)
    {
        var years = lanes.SelectMany(l => new[] { l.StartYear, l.EndYear }).Concat(events.Select(e => e.Year))
            .OfType<int>().Where(y => y > 0).ToList();
        return years.Count == 0 ? (0, 0) : (years.Min() - 1, years.Max() + 2);
    }

    public static IReadOnlyList<RiverBridge> Bridges(IReadOnlyList<ContinuityRun> lanes, IReadOnlyList<EventShelfItem> events)
    {
        var bridges = new List<RiverBridge>();
        foreach (var e in events.Where(e => e.Year > 0))
        {
            var rows = lanes.Select((l, i) => (l, i)).Where(x => e.Nodes.Any(n => n.SeriesId == x.l.SeriesId)).Select(x => x.i).ToList();
            if (rows.Count > 0)
            {
                bridges.Add(new RiverBridge(e.Id, e.Name, e.Year!.Value, e.Progress, Math.Abs(e.Id - 1) % 8, rows.Min(), rows.Max()));
            }
        }

        return bridges;
    }
}

public sealed class RiverControl : Control
{
    public static readonly StyledProperty<ContinuityShelfItem?> ContinuityProperty =
        AvaloniaProperty.Register<RiverControl, ContinuityShelfItem?>(nameof(Continuity));

    private const double LabelWidth = 150;
    private IReadOnlyList<ContinuityRun> _lanes = Array.Empty<ContinuityRun>();
    private IReadOnlyList<RiverBridge> _bridges = Array.Empty<RiverBridge>();
    private int _focused = -1;

    public event Action<int>? Hovered;
    public event Action<int>? Opened;

    static RiverControl()
    {
        AffectsRender<RiverControl>(ContinuityProperty);
        FocusableProperty.OverrideDefaultValue<RiverControl>(true);
    }

    public RiverControl()
    {
        ClipToBounds = false;
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public ContinuityShelfItem? Continuity
    {
        get => GetValue(ContinuityProperty);
        set => SetValue(ContinuityProperty, value);
    }

    internal IReadOnlyList<RiverBridge> Bridges => _bridges;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContinuityProperty)
        {
            _lanes = Continuity is { } c ? RiverLayout.Lanes(c) : Array.Empty<ContinuityRun>();
            _bridges = Continuity is { } events ? RiverLayout.Bridges(_lanes, events.Events) : Array.Empty<RiverBridge>();
            _focused = -1;
            InvalidateVisual();
        }
    }

    private double X(int year)
    {
        var (low, high) = RiverLayout.Years(_lanes, Continuity?.Events ?? Array.Empty<EventShelfItem>());
        return LabelWidth + (year - low) / (double)Math.Max(1, high - low) * Math.Max(1, Bounds.Width - LabelWidth - 24);
    }

    private double Y(int lane) => _lanes.Count > 1 ? 14 + lane * (Bounds.Height - 34) / (_lanes.Count - 1) : Bounds.Height / 2;

    private Rect BridgeRect(RiverBridge b) => new(X(b.Year) - 6, Y(b.FirstLane) - 7, 12, Y(b.LastLane) - Y(b.FirstLane) + 14);

    private int At(Point p)
    {
        for (int i = _bridges.Count - 1; i >= 0; i--)
        {
            if (BridgeRect(_bridges[i]).Inflate(4).Contains(p))
            {
                return i;
            }
        }

        return -1;
    }

    private void Focus(int index)
    {
        if (index < 0 || index >= _bridges.Count || index == _focused)
        {
            return;
        }

        _focused = index;
        InvalidateVisual();
        Hovered?.Invoke(_bridges[index].EventId);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int index = At(e.GetPosition(this));
        Cursor = index >= 0 ? new Cursor(StandardCursorType.Hand) : null;
        Focus(index);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        int index = At(e.GetPosition(this));
        if (index < 0)
        {
            return;
        }

        e.Handled = true;
        int id = _bridges[index].EventId;
        Dispatcher.UIThread.Post(() => Opened?.Invoke(id));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_bridges.Count == 0 || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left:
                Focus(Math.Max(0, _focused - 1));
                break;
            case Key.Right:
                Focus(Math.Min(_bridges.Count - 1, _focused + 1));
                break;
            case Key.Enter when _focused >= 0:
                int id = _bridges[_focused].EventId;
                Dispatcher.UIThread.Post(() => Opened?.Invoke(id));
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Continuity is null || _lanes.Count == 0)
        {
            return;
        }

        Color Res(string key) => EventMapPalette.ResolveColor(this, key);
        var muted = new ImmutableSolidColorBrush(Res("PbTextMutedColor"));
        var text = new ImmutableSolidColorBrush(Res("PbTextColor"));
        var border = new Pen(new ImmutableSolidColorBrush(Res("PbBorderColor")), 1);
        var ground = new ImmutableSolidColorBrush(Res("PbSurface2Color"));
        var gold = new ImmutableSolidColorBrush(Res("PbBadgeColor"));
        var family = Avalonia.Controls.Documents.TextElement.GetFontFamily(this);

        FormattedText Text(string value, double size, IBrush brush, double width, FontWeight weight = FontWeight.Normal) =>
            new(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(family, weight: weight), size, brush)
            {
                MaxTextWidth = Math.Max(1, width),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
            };

        var (low, high) = RiverLayout.Years(_lanes, Continuity.Events);
        int step = Math.Max(1, (int)Math.Ceiling((high - low) / 8.0));
        for (int year = low + 1; year < high && low > 0; year += step)
        {
            context.DrawLine(border, new Point(X(year), 4), new Point(X(year), Bounds.Height - 14));
            context.DrawText(Text(year.ToString(CultureInfo.InvariantCulture), 10, muted, 60), new Point(X(year) + 3, Bounds.Height - 13));
        }

        bool labels = _lanes.Count < 2 || Y(1) - Y(0) >= 11;
        for (int i = 0; i < _lanes.Count; i++)
        {
            var run = _lanes[i];
            var color = new ImmutableSolidColorBrush(EventMapPalette.ResolveColor(this, i), 0.55);
            context.FillRectangle(color, new Rect(0, Y(i) - 6, 3, 12), 1.5f);
            if (labels)
            {
                var label = Text(run.Name, 11, muted, LabelWidth - 24, FontWeight.SemiBold);
                context.DrawText(label, new Point(10, Y(i) - label.Height / 2));
            }

            if (run.StartYear is int start && start > 0)
            {
                double from = X(start), to = X(Math.Max(start + 1, run.EndYear ?? start + 1));
                context.DrawLine(new Pen(color, 6, lineCap: PenLineCap.Round), new Point(from, Y(i)), new Point(to, Y(i)));
            }
        }

        var taken = new List<Rect>();
        for (int i = 0; i < _bridges.Count; i++)
        {
            taken.Add(BridgeRect(_bridges[i]));
        }

        for (int i = 0; i < _bridges.Count; i++)
        {
            var bridge = _bridges[i];
            var rect = BridgeRect(bridge);
            if (i == _focused)
            {
                rect = rect.Inflate(new Thickness(3, 0));
            }

            var color = new ImmutableSolidColorBrush(EventMapPalette.ResolveColor(this, bridge.ColorIndex));
            context.DrawRectangle(ground, new Pen(color, 2), rect, 4, 4);
            double filled = Math.Max(0, (rect.Height - 4) * bridge.Progress);
            if (filled > 0)
            {
                context.DrawRectangle(gold, null, new Rect(rect.X + 2, rect.Y + 2, rect.Width - 4, filled), 2, 2);
            }

            double room = Bounds.Width - rect.Right - 4;
            if (room > 30)
            {
                var name = Text(bridge.Name, 11, i == _focused ? text : muted, Math.Min(180, room), FontWeight.Bold);
                var plate = new[] { rect.Y, rect.Y - name.Height - 2, rect.Bottom + 2, rect.Y - 2 * (name.Height + 2), rect.Bottom + name.Height + 4 }
                    .Select(y => new Rect(rect.Right + 3, y, name.Width + 6, name.Height))
                    .FirstOrDefault(candidate => !taken.Any(other => other.Intersects(candidate)), new Rect(rect.Right + 3, rect.Y, name.Width + 6, name.Height));
                taken.Add(plate);
                context.FillRectangle(ground, plate);
                context.DrawText(name, new Point(plate.X + 3, plate.Y));
            }
        }
    }
}
