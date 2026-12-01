using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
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
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CosmeticThumbnailSettings.OverlaySettingsChanged -= InvalidateVisual;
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
        context.DrawRectangle(ResolveBrush("PbAccentBrush", Colors.Orange), null, source.IsRightToLeft
            ? new Rect(w - filled, top, filled, BarHeight)
            : new Rect(0, top, filled, BarHeight));
    }

    private IBrush ResolveBrush(string key, Color fallback)
        => this.TryFindResource(key, out object? value) && value is IBrush brush ? brush : new SolidColorBrush(fallback);
}
