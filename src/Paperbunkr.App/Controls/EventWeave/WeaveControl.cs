using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls.EventMap;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls.EventWeave;

public sealed class WeaveControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<StoryNode>?> NodesProperty =
        AvaloniaProperty.Register<WeaveControl, IReadOnlyList<StoryNode>?>(nameof(Nodes));

    public static readonly StyledProperty<bool> MiniProperty = AvaloniaProperty.Register<WeaveControl, bool>(nameof(Mini));

    private const double LabelWidth = 150;
    private const double Edge = 12;
    private IReadOnlyList<StoryLane> _lanes = Array.Empty<StoryLane>();
    private (double X, double Y)[] _points = Array.Empty<(double, double)>();
    private int _next = -1;
    private int _cursor;
    private int? _solo;
    private double _reveal = 1;
    private double _phase;
    private DateTime _revealStart;
    private DispatcherTimer? _timer;
    private int _replay = -1;
    private DispatcherTimer? _replayTimer;

    public event Action<int>? CursorMoved;
    public event Action<int>? Activated;
    public event Action<int>? Opened;
    public event Action<int?>? SoloChanged;

    static WeaveControl()
    {
        AffectsRender<WeaveControl>(NodesProperty, MiniProperty);
        FocusableProperty.OverrideDefaultValue<WeaveControl>(true);
    }

    public WeaveControl()
    {
        ClipToBounds = false;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        ResourcesChanged += (_, _) => InvalidateVisual();
    }

    public IReadOnlyList<StoryNode>? Nodes
    {
        get => GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public bool Mini
    {
        get => GetValue(MiniProperty);
        set => SetValue(MiniProperty, value);
    }

    public int Cursor1 => _cursor;

    public int? Solo => _solo;

    public bool IsReplaying => _replay >= 0;

    internal IReadOnlyList<(double X, double Y)> Points => _points;

    internal IReadOnlyList<StoryLane> LaneOrder => _lanes;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NodesProperty)
        {
            StopReplay();
            var nodes = Nodes ?? Array.Empty<StoryNode>();
            _lanes = EventStory.Lanes(nodes);
            _next = EventStory.NextUp(nodes);
            _solo = null;
            Layout();
            _cursor = Home;
            StartReveal();
            CursorMoved?.Invoke(_cursor);
        }
        else if (change.Property == BoundsProperty)
        {
            Layout();
            InvalidateVisual();
        }
    }

    private int Home => _next >= 0 ? _next : 0;

    private void Layout()
    {
        var nodes = Nodes ?? Array.Empty<StoryNode>();
        double left = Mini ? 3 : LabelWidth;
        double right = Math.Max(left + 1, Bounds.Width - (Mini ? 3 : Edge));
        double top = Mini ? 4 : Edge;
        _points = EventStory.Points(nodes, _lanes, left, right, top, Math.Max(top, Bounds.Height - top));
        _cover = 0;
        if (_lanes.Count != 1 || nodes.Count < 2)
        {
            return;
        }

        double middle = Bounds.Height / 2;
        if (Mini)
        {
            double swing = Math.Max(0, middle - top - 2);
            _points = _points.Select((p, i) => (p.X, middle + (i % 2 == 0 ? swing : -swing) * 0.7)).ToArray();
            return;
        }

        double step = (right - left) / (nodes.Count - 1);
        _cover = Math.Min(48, step - 6);
        if (_cover < 24)
        {
            _cover = 0;
        }

        if (_cover > 0)
        {
            left += _cover / 2;
            right -= _cover / 2;
            step = (right - left) / (nodes.Count - 1);
        }

        double reach = _cover > 0 ? Math.Max(0, middle - _cover * 0.75 - 4) : Math.Max(0, middle - Edge - 8);
        _points = Enumerable.Range(0, nodes.Count)
            .Select(i => (left + i * step, middle + (i % 2 == 0 ? reach : -reach)))
            .ToArray();
        LoadCovers(nodes);
    }

    private double _cover;
    private readonly Dictionary<string, Bitmap?> _covers = new(StringComparer.Ordinal);

    private void LoadCovers(IReadOnlyList<StoryNode> nodes)
    {
        if (_cover <= 0)
        {
            return;
        }

        foreach (var key in nodes.Select(n => n.CoverKey).OfType<string>())
        {
            if (_covers.ContainsKey(key))
            {
                continue;
            }

            if (CoverImageCache.TryGetCached(key, out var cached))
            {
                _covers[key] = cached;
                continue;
            }

            _covers[key] = null;
            string stem = key;
            Task.Run(() => CoverImageCache.DecodeFromDisk(stem)).ContinueWith(
                t =>
                {
                    if (t.IsCompletedSuccessfully && t.Result is { } decoded)
                    {
                        Dispatcher.UIThread.Post(() =>
                        {
                            _covers[stem] = CoverImageCache.StoreIfAbsent(stem, decoded);
                            InvalidateVisual();
                        });
                    }
                },
                TaskScheduler.Default);
        }
    }

    private void DrawCover(DrawingContext context, StoryNode node, Point centre, bool next, Color accent, Color gold, Color muted, Color danger, Color ground)
    {
        var rect = new Rect(centre.X - _cover / 2, centre.Y - _cover * 0.75, _cover, _cover * 1.5);
        var rounded = new RoundedRect(rect, 6);
        context.DrawRectangle(new ImmutableSolidColorBrush(ground), null, rounded);
        if (node.CoverKey is { } key && _covers.TryGetValue(key, out var bitmap) && bitmap is not null)
        {
            var size = bitmap.Size;
            double scale = Math.Max(rect.Width / size.Width, rect.Height / size.Height);
            var part = new Rect((size.Width - rect.Width / scale) / 2, (size.Height - rect.Height / scale) / 2, rect.Width / scale, rect.Height / scale);
            using (context.PushClip(rounded))
            {
                context.DrawImage(bitmap, part, rect);
            }
        }

        var colour = node.IsGhost ? danger : next ? accent : node.IsRead ? gold : muted;
        context.DrawRectangle(null, new Pen(new ImmutableSolidColorBrush(colour), next ? 3 : 2,
            node.IsGhost ? new DashStyle(new double[] { 2, 1.5 }, 0) : null), rounded);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        StartTimer();
        if (Mini && this.FindAncestorOfType<Button>() is { } host)
        {
            _host = host;
            host.PointerEntered += OnHostEntered;
        }
    }

    private Button? _host;
    private DispatcherTimer? _trace;

    private void OnHostEntered(object? sender, PointerEventArgs e)
    {
        if (!MotionPolicy.AllowsMotion(MotionRole.Replace))
        {
            return;
        }

        _trace?.Stop();
        var start = DateTime.UtcNow;
        _reveal = 0;
        _trace = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(32) };
        _trace.Tick += (_, _) =>
        {
            double t = (DateTime.UtcNow - start).TotalMilliseconds / 800;
            _reveal = t >= 1 ? 1 : 1 - Math.Pow(1 - t, 3);
            InvalidateVisual();
            if (t >= 1)
            {
                _trace?.Stop();
            }
        };
        _trace.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer?.Stop();
        _timer = null;
        _trace?.Stop();
        if (_host is not null)
        {
            _host.PointerEntered -= OnHostEntered;
            _host = null;
        }

        StopReplay();
    }

    private void StartReveal()
    {
        _reveal = !Mini && MotionPolicy.AllowsMotion(MotionRole.Replace) ? 0 : 1;
        _revealStart = DateTime.UtcNow;
        StartTimer();
        InvalidateVisual();
    }

    private void StartTimer()
    {
        if (_timer is not null || Mini || !this.IsAttachedToVisualTree() || !MotionPolicy.AllowsContinuous())
        {
            if (!MotionPolicy.AllowsContinuous())
            {
                _reveal = 1;
            }

            return;
        }

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) =>
        {
            if (!IsEffectivelyVisible)
            {
                return;
            }

            _phase = (_phase + 0.45) % 16;
            if (_reveal < 1)
            {
                double t = (DateTime.UtcNow - _revealStart).TotalMilliseconds / 1100;
                _reveal = t >= 1 ? 1 : 1 - Math.Pow(1 - t, 3);
            }

            InvalidateVisual();
        };
        _timer.Start();
    }

    public void MoveCursor(int index)
    {
        if (_points.Length == 0)
        {
            return;
        }

        index = Math.Clamp(index, 0, _points.Length - 1);
        if (index == _cursor)
        {
            return;
        }

        _cursor = index;
        InvalidateVisual();
        CursorMoved?.Invoke(index);
    }

    public void ResetCursor() => MoveCursor(Home);

    public void ToggleReplay()
    {
        if (_replayTimer is not null)
        {
            StopReplay();
            ResetCursor();
            return;
        }

        if (_points.Length == 0)
        {
            return;
        }

        _replay = 0;
        MoveCursor(0);
        _replayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(MotionPolicy.AllowsContinuous() ? 170 : 400) };
        _replayTimer.Tick += (_, _) =>
        {
            if (++_replay >= _points.Length)
            {
                StopReplay();
                ResetCursor();
                return;
            }

            MoveCursor(_replay);
        };
        _replayTimer.Start();
    }

    private void StopReplay()
    {
        _replayTimer?.Stop();
        _replayTimer = null;
        _replay = -1;
    }

    private int LaneLabelAt(Point p)
    {
        if (Mini || p.X >= LabelWidth - 8 || _lanes.Count == 0)
        {
            return -1;
        }

        var centres = EventStory.LaneCentres(_lanes.Count, Edge, Math.Max(Edge, Bounds.Height - Edge));
        for (int i = 0; i < centres.Length; i++)
        {
            if (Math.Abs(centres[i] - p.Y) <= 9)
            {
                return i;
            }
        }

        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Mini || _points.Length == 0)
        {
            return;
        }

        var p = e.GetPosition(this);
        if (LaneLabelAt(p) >= 0)
        {
            Cursor = new Cursor(StandardCursorType.Hand);
            return;
        }

        Cursor = new Cursor(StandardCursorType.Cross);
        if (!IsReplaying)
        {
            MoveCursor(EventStory.Nearest(_points, p.X));
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (!Mini && !IsReplaying)
        {
            ResetCursor();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Mini || _points.Length == 0 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var p = e.GetPosition(this);
        e.Handled = true;
        int lane = LaneLabelAt(p);
        if (lane >= 0)
        {
            ToggleSolo(_lanes[lane].SeriesId);
            return;
        }

        MoveCursor(EventStory.Nearest(_points, p.X));
        int index = _cursor;
        if (e.ClickCount >= 2)
        {
            Dispatcher.UIThread.Post(() => Opened?.Invoke(index));
        }
        else
        {
            Dispatcher.UIThread.Post(() => Activated?.Invoke(index));
        }
    }

    public void ToggleSolo(int seriesId)
    {
        _solo = _solo == seriesId ? null : seriesId;
        InvalidateVisual();
        SoloChanged?.Invoke(_solo);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Mini || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left:
                MoveCursor(_cursor - 1);
                break;
            case Key.Right:
                MoveCursor(_cursor + 1);
                break;
            case Key.Enter:
                int index = _cursor;
                Dispatcher.UIThread.Post(() => Activated?.Invoke(index));
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private static StreamGeometry Curve(IReadOnlyList<(double X, double Y)> points, int count)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(new Point(points[0].X, points[0].Y), false);
        for (int i = 1; i < count; i++)
        {
            double mid = (points[i - 1].X + points[i].X) / 2;
            g.CubicBezierTo(new Point(mid, points[i - 1].Y), new Point(mid, points[i].Y), new Point(points[i].X, points[i].Y));
        }

        g.EndFigure(false);
        return geometry;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var nodes = Nodes;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (nodes is null || nodes.Count == 0 || _points.Length != nodes.Count)
        {
            return;
        }

        Color Res(string key) => EventMapPalette.ResolveColor(this, key);
        var gold = Res("PbBadgeColor");
        var accent = Res("PbAccentColor");
        var text = Res("PbTextColor");
        var muted = Res("PbTextMutedColor");
        var danger = Res("PbDangerColor");
        var ground = Res("PbSurface2Color");
        var lane = _lanes.Select((l, i) => (l.SeriesId, i)).ToDictionary(x => x.SeriesId, x => x.i);
        Color LaneColor(int seriesId) => EventMapPalette.ResolveColor(this, lane[seriesId]);

        if (!Mini)
        {
            foreach (var strand in _lanes)
            {
                var own = _points.Where((_, i) => nodes[i].SeriesId == strand.SeriesId).ToList();
                if (own.Count == 1)
                {
                    own = [(own[0].X - 9, own[0].Y), (own[0].X + 9, own[0].Y)];
                }

                double opacity = _solo is null ? 0.22 : _solo == strand.SeriesId ? 0.65 : 0.05;
                var pen = new Pen(new ImmutableSolidColorBrush(LaneColor(strand.SeriesId), opacity), 9, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                context.DrawGeometry(null, pen, Curve(own, own.Count));
            }
        }

        var full = Curve(_points, _points.Length);
        context.DrawGeometry(null, new Pen(new ImmutableSolidColorBrush(muted, 0.55), Mini ? 1.2 : 2), full);

        int lit = _next < 0 ? _points.Length - 1 : _next;
        if (lit > 0)
        {
            var path = Curve(_points, lit + 1);
            double edge = _reveal >= 1 ? Bounds.Width : _points[0].X + (_points[lit].X - _points[0].X) * _reveal + 2;
            using (context.PushClip(new Rect(0, -8, edge, Bounds.Height + 16)))
            {
                if (!Mini)
                {
                    context.DrawGeometry(null, new Pen(new ImmutableSolidColorBrush(gold, 0.25), 8, lineCap: PenLineCap.Round), path);
                }

                context.DrawGeometry(null, new Pen(new ImmutableSolidColorBrush(gold), Mini ? 2 : 3, lineCap: PenLineCap.Round), path);
                if (!Mini && _timer is not null)
                {
                    var flow = new Pen(new ImmutableSolidColorBrush(text, 0.55), 2, new DashStyle(new double[] { 1.5, 6.5 }, -_phase / 2));
                    context.DrawGeometry(null, flow, path);
                }
            }
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var centre = new Point(_points[i].X, _points[i].Y);
            bool next = i == _next;
            bool core = node.IsMain;
            double radius = Mini ? (core ? 2.6 : 1.8) : next ? 8 : core ? 6.5 : 4.5;
            if (!Mini && _reveal < 1)
            {
                double local = Math.Clamp(_reveal * 1.35 - (double)i / nodes.Count * 0.35, 0, 1);
                radius *= local;
            }

            double opacity = _solo is null || _solo == node.SeriesId ? 1 : 0.22;
            using var _ = context.PushOpacity(opacity);
            if (_cover > 0)
            {
                DrawCover(context, node, centre, next, accent, gold, muted, danger, ground);
                continue;
            }

            var color = node.IsGhost ? danger : LaneColor(node.SeriesId);
            IBrush fill = new ImmutableSolidColorBrush(next ? accent : node.IsRead ? gold : Mini ? color : ground);
            IPen? stroke = Mini ? null : new Pen(new ImmutableSolidColorBrush(next ? text : node.IsRead ? gold : color), 2.2,
                node.IsGhost ? new DashStyle(new double[] { 1.5, 1.2 }, 0) : null);
            if (core && !Mini)
            {
                var diamond = new StreamGeometry();
                using (var g = diamond.Open())
                {
                    g.BeginFigure(centre + new Vector(0, -radius - 1), true);
                    g.LineTo(centre + new Vector(radius + 1, 0));
                    g.LineTo(centre + new Vector(0, radius + 1));
                    g.LineTo(centre + new Vector(-radius - 1, 0));
                    g.EndFigure(true);
                }

                context.DrawGeometry(fill, stroke, diamond);
            }
            else
            {
                context.DrawEllipse(fill, stroke, centre, radius, radius);
            }

            if (next && !Mini && _timer is not null)
            {
                double t = _phase / 16;
                context.DrawEllipse(null, new Pen(new ImmutableSolidColorBrush(accent, 1 - t), 2), centre, 9 + t * 11, 9 + t * 11);
            }
        }

        if (Mini)
        {
            return;
        }

        var centres = EventStory.LaneCentres(_lanes.Count, Edge, Math.Max(Edge, Bounds.Height - Edge));
        bool labels = _lanes.Count <= 1 || centres.Length < 2 || centres[1] - centres[0] >= 11;
        for (int i = 0; i < _lanes.Count; i++)
        {
            var strand = _lanes[i];
            context.FillRectangle(new ImmutableSolidColorBrush(LaneColor(strand.SeriesId)), new Rect(0, centres[i] - 7, 3, 14), 1.5f);
            if (!labels && _solo != strand.SeriesId)
            {
                continue;
            }

            var label = new FormattedText(strand.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(Avalonia.Controls.Documents.TextElement.GetFontFamily(this), weight: FontWeight.SemiBold),
                11, new ImmutableSolidColorBrush(_solo == strand.SeriesId ? text : muted))
            {
                MaxTextWidth = LabelWidth - 24,
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
            };
            context.DrawText(label, new Point(10, centres[i] - label.Height / 2));
        }

        if (_cursor >= 0 && _cursor < _points.Length && _cover > 0)
        {
            var at = new Point(_points[_cursor].X, _points[_cursor].Y);
            var frame = new Rect(at.X - _cover / 2 - 3, at.Y - _cover * 0.75 - 3, _cover + 6, _cover * 1.5 + 6);
            context.DrawRectangle(null, new Pen(new ImmutableSolidColorBrush(IsKeyboardFocusWithin ? accent : text), 2), new RoundedRect(frame, 8));
        }
        else if (_cursor >= 0 && _cursor < _points.Length)
        {
            var at = new Point(_points[_cursor].X, _points[_cursor].Y);
            context.DrawLine(new Pen(new ImmutableSolidColorBrush(text, 0.7), 1.5), new Point(at.X, 0), new Point(at.X, Bounds.Height));
            context.DrawEllipse(null, new Pen(new ImmutableSolidColorBrush(text), 2), at, 11, 11);
            if (IsKeyboardFocusWithin)
            {
                context.DrawEllipse(null, new Pen(new ImmutableSolidColorBrush(accent), 2), at, 15, 15);
            }
        }
    }
}
