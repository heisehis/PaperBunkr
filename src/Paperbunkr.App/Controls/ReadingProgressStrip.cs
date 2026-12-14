using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Controls;

public sealed class ReadingProgressStrip : Control
{
    public static readonly StyledProperty<IReadOnlyList<ReadingProgressSegment>?> SegmentsProperty =
        AvaloniaProperty.Register<ReadingProgressStrip, IReadOnlyList<ReadingProgressSegment>?>(nameof(Segments));

    public static readonly StyledProperty<IBrush?> ReadBrushProperty =
        AvaloniaProperty.Register<ReadingProgressStrip, IBrush?>(nameof(ReadBrush));

    public static readonly StyledProperty<IBrush?> UnreadBrushProperty =
        AvaloniaProperty.Register<ReadingProgressStrip, IBrush?>(nameof(UnreadBrush));

    public const double DotSize = 4;
    public const double DotSpacing = 2;
    private const double DotRadius = 2;

    static ReadingProgressStrip()
    {
        AffectsMeasure<ReadingProgressStrip>(SegmentsProperty);
        AffectsRender<ReadingProgressStrip>(SegmentsProperty, ReadBrushProperty, UnreadBrushProperty);
    }

    public ReadingProgressStrip()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    public IReadOnlyList<ReadingProgressSegment>? Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public IBrush? ReadBrush
    {
        get => GetValue(ReadBrushProperty);
        set => SetValue(ReadBrushProperty, value);
    }

    public IBrush? UnreadBrush
    {
        get => GetValue(UnreadBrushProperty);
        set => SetValue(UnreadBrushProperty, value);
    }

    public static double WidthFor(int count) => count <= 0 ? 0 : (count * DotSize) + ((count - 1) * DotSpacing);

    protected override Size MeasureOverride(Size availableSize)
    {
        int count = Segments?.Count ?? 0;
        return count == 0 ? default : new Size(WidthFor(count), DotSize);
    }

    public override void Render(DrawingContext context)
    {
        var segments = Segments;
        if (segments is null)
        {
            return;
        }

        for (int i = 0; i < segments.Count; i++)
        {
            var brush = segments[i].IsRead ? ReadBrush : UnreadBrush;
            if (brush is null)
            {
                continue;
            }

            var rect = new Rect(i * (DotSize + DotSpacing), 0, DotSize, DotSize);
            context.DrawRectangle(brush, null, new RoundedRect(rect, DotRadius));
        }
    }
}
