using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Stats;

public sealed class SlotStrip : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<GapSlot>?> SlotsProperty =
        AvaloniaProperty.Register<SlotStrip, IReadOnlyList<GapSlot>?>(nameof(Slots));

    static SlotStrip() => AffectsRender<SlotStrip>(SlotsProperty);

    public IReadOnlyList<GapSlot>? Slots { get => GetValue(SlotsProperty); set => SetValue(SlotsProperty, value); }

    private double Band => Slots is { Count: > 0 } slots ? Math.Min(14, Bounds.Width / slots.Count) : 0;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Slots is not { Count: > 0 } slots)
        {
            return;
        }

        double band = Band;
        double width = Math.Max(1, band > 3 ? band - 2 : band);
        var owned = Brush("PbControlBorderBrush");
        var missing = new Pen(Brush("PbAccentBrush"), 1.5, new DashStyle(new double[] { 2, 1.5 }, 0));
        for (int i = 0; i < slots.Count; i++)
        {
            var rect = new Rect(i * band, 0, width, Bounds.Height);
            if (slots[i].IsMissing)
            {
                context.DrawRectangle(null, missing, rect.Deflate(0.75), 2, 2);
            }
            else
            {
                context.DrawRectangle(owned, null, new RoundedRect(rect, 2, 2, 0, 0));
            }
        }
    }

    protected override string? TipAt(Point point)
    {
        if (Slots is not { Count: > 0 } slots || point.X < 0)
        {
            return null;
        }

        int index = (int)(point.X / Band);
        return index < slots.Count ? slots[index].Tip : null;
    }
}
