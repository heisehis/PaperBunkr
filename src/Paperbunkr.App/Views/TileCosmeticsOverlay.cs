using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Paperbunkr.App.Theming.Motion;
using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Views;

public sealed class TileCosmeticsOverlay : Control
{
    private const double SpineWidth = 16;

    public const double BarHeight = 4;

    private static LinearGradientBrush BuildSpine(bool mirrored) => new()
    {
        StartPoint = new RelativePoint(mirrored ? 1 : 0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(mirrored ? 0 : 1, 0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromArgb(0x66, 0, 0, 0), 0.0),
            new GradientStop(Color.FromArgb(0x40, 0, 0, 0), 0.30),
            new GradientStop(Color.FromArgb(0x70, 0, 0, 0), 0.50),
            new GradientStop(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 0.66),
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0),
        },
    };

    private static readonly IBrush SpineLeft = BuildSpine(false).ToImmutable();
    private static readonly IBrush SpineRight = BuildSpine(true).ToImmutable();
    private static readonly IBrush BarTrack = new SolidColorBrush(Color.FromArgb(0x8C, 0, 0, 0)).ToImmutable();

    public TileCosmeticsOverlay()
    {
        IsHitTestVisible = false;
        DataContextChanged += (_, _) => InvalidateVisual();
    }

    public static bool ShowsProgressBar(double readFraction, bool isFinished) =>
        !isFinished && readFraction > 0.005 && readFraction < 0.999;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        CosmeticThumbnailSettings.OverlaySettingsChanged += InvalidateVisual;
        _cover = this.FindAncestorOfType<Border>() is { } border && border.Classes.Contains("cover") ? border : null;
        if (_cover is not null)
        {
            _cover.PointerMoved += OnCoverPointerMoved;
            _cover.PointerExited += OnCoverPointerExited;
        }
    }

    private const double TiltDegrees = 24;
    private const double HoverScale = 1.07;
    private const double HoverLift = -8;

    private Border? _cover;
    private Point? _light;

    internal bool IsTilted => _light is not null;

    private void OnCoverPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_cover is null || _cover.Bounds.Width <= 0 || _cover.Bounds.Height <= 0 || !MotionPolicy.AllowsMotion(MotionRole.Hover))
        {
            return;
        }

        var point = e.GetPosition(this);
        double x = Math.Clamp(point.X / Math.Max(1, Bounds.Width), 0, 1);
        double y = Math.Clamp(point.Y / Math.Max(1, Bounds.Height), 0, 1);
        _cover.Transitions = new Transitions();
        _cover.RenderTransform = new TransformGroup
        {
            Children =
            {
                new ScaleTransform(HoverScale, HoverScale),
                new Rotate3DTransform { AngleX = (0.5 - y) * TiltDegrees, AngleY = (x - 0.5) * TiltDegrees, Depth = 420 },
                new TranslateTransform(0, HoverLift),
            },
        };

        _light = new Point(x, y);
        Raise(true);
        InvalidateVisual();
    }

    private Control? _raised;

    private void Raise(bool raised)
    {
        if (!raised)
        {
            if (_raised is not null)
            {
                _raised.ZIndex = 0;
                _raised = null;
            }

            return;
        }

        _raised ??= this.GetVisualAncestors().OfType<Control>().FirstOrDefault(c => c.GetVisualParent() is Panel panel
            && panel.GetVisualParent() is Avalonia.Controls.Presenters.ItemsPresenter);
        if (_raised is not null)
        {
            _raised.ZIndex = 10;
        }
    }

    private void OnCoverPointerExited(object? sender, PointerEventArgs e) => ResetTilt();

    private void ResetTilt()
    {
        if (_light is null)
        {
            return;
        }

        _cover?.ClearValue(Visual.RenderTransformProperty);
        _cover?.ClearValue(Animatable.TransitionsProperty);
        _light = null;
        Raise(false);
        InvalidateVisual();
    }

    private static IBrush BuildLight(Point at) => new RadialGradientBrush
    {
        Center = new RelativePoint(at, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(at, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.7, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromArgb(0x73, 0xFF, 0xFF, 0xFF), 0.0),
            new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0),
        },
    };

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CosmeticThumbnailSettings.OverlaySettingsChanged -= InvalidateVisual;
        if (_cover is not null)
        {
            ResetTilt();
            _cover.PointerMoved -= OnCoverPointerMoved;
            _cover.PointerExited -= OnCoverPointerExited;
            _cover = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        if (DataContext is not ITileProgressSource source || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        if (CosmeticThumbnailSettings.BindingSpine)
        {
            DrawSpine(context, source.IsRightToLeft);
        }

        if (CosmeticThumbnailSettings.ProgressRing && ShowsProgressBar(source.ReadFraction, source.IsFinished))
        {
            DrawBar(context, source);
        }

        if (DataContext is ITileCollectionSource { CollectionBadges.Count: > 0 } collections)
        {
            DrawBadges(context, collections.CollectionBadges);
        }

        if (_light is { } light)
        {
            context.DrawRectangle(BuildLight(light), null, new Rect(Bounds.Size));
        }
    }

    public const double BadgeSize = 6;
    public const double BadgeGap = 3;
    public const int MaxBadgeDots = 3;
    private const double BadgeInset = 8;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Color, IBrush> DotBrushes = new();

    public static IReadOnlyList<Rect> BadgeDotRects(int count, double height)
    {
        int shown = Math.Min(count, MaxBadgeDots);
        double top = height - BarHeight - BadgeSize - 5;
        var rects = new List<Rect>(shown);
        for (int i = 0; i < shown; i++)
        {
            rects.Add(new Rect(BadgeInset + (i * (BadgeSize + BadgeGap)), top, BadgeSize, BadgeSize));
        }

        return rects;
    }

    private void DrawBadges(DrawingContext context, IReadOnlyList<CollectionBadge> badges)
    {
        var rects = BadgeDotRects(badges.Count, Bounds.Height);
        var outline = new Pen(BarTrack, 1);
        for (int i = 0; i < rects.Count; i++)
        {
            var accent = badges[i].Accent;
            IBrush fill = accent is Color color
                ? DotBrushes.GetOrAdd(color, c => new SolidColorBrush(c).ToImmutable())
                : ResolveBrush("PbAccentBrush", Colors.Orange);
            context.DrawEllipse(fill, outline, rects[i].Center, BadgeSize / 2, BadgeSize / 2);
        }

        if (badges.Count > MaxBadgeDots)
        {
            var last = rects[^1];
            var text = new FormattedText($"+{badges.Count - MaxBadgeDots}", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                Typeface.Default, 9, Brushes.White);
            context.DrawText(text, new Point(last.Right + BadgeGap, last.Center.Y - (text.Height / 2)));
        }
    }

    private void DrawSpine(DrawingContext context, bool rightToLeft)
    {
        double h = Bounds.Height;
        double w = Bounds.Width;
        context.DrawRectangle(rightToLeft ? SpineRight : SpineLeft, null, rightToLeft
            ? new Rect(w - SpineWidth, 0, SpineWidth, h)
            : new Rect(0, 0, SpineWidth, h));
    }

    private void DrawBar(DrawingContext context, ITileProgressSource source)
    {
        double w = Bounds.Width;
        double top = Bounds.Height - BarHeight;
        double filled = Math.Round(w * Math.Clamp(source.ReadFraction, 0.0, 1.0));

        context.DrawRectangle(BarTrack, null, new Rect(0, top, w, BarHeight));
        context.DrawRectangle(ResolveBrush("PbBadgeBrush", Colors.Gold), null, source.IsRightToLeft
            ? new Rect(w - filled, top, filled, BarHeight)
            : new Rect(0, top, filled, BarHeight));
    }

    private IBrush ResolveBrush(string key, Color fallback)
        => this.TryFindResource(key, out object? value) && value is IBrush brush ? brush : new SolidColorBrush(fallback);
}
