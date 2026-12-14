using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Stats;

public sealed class ActivityHeatmap : ChartBase
{
    private const int Weeks = 53;
    private const double DayLabels = 30;
    private const double MonthLabels = 16;
    private const double MaxCell = 18;

    public static readonly StyledProperty<IReadOnlyDictionary<DateOnly, int>?> DataProperty =
        AvaloniaProperty.Register<ActivityHeatmap, IReadOnlyDictionary<DateOnly, int>?>(nameof(Data));

    public static readonly StyledProperty<ICommand?> OpenCommandProperty =
        AvaloniaProperty.Register<ActivityHeatmap, ICommand?>(nameof(OpenCommand));

    private DateOnly? _cursor;
    private DateOnly? _hover;

    static ActivityHeatmap()
    {
        AffectsRender<ActivityHeatmap>(DataProperty);
        FocusableProperty.OverrideDefaultValue<ActivityHeatmap>(true);
    }

    public ActivityHeatmap()
    {
        Cursor = new Cursor(StandardCursorType.Hand);
        AutomationProperties.SetName(this, "Reading activity for the last year. Arrows move, Enter shows the day.");
    }

    public IReadOnlyDictionary<DateOnly, int>? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }

    public ICommand? OpenCommand { get => GetValue(OpenCommandProperty); set => SetValue(OpenCommandProperty, value); }

    private static DateOnly TodayDate => DateOnly.FromDateTime(DateTime.Now);

    private static DateOnly GridStart => TodayDate.AddDays(-(int)TodayDate.DayOfWeek).AddDays(-7 * (Weeks - 1));

    private static double CellFor(double width) => Math.Clamp((width - DayLabels) / Weeks, 4, MaxCell);

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? DayLabels + Weeks * 14 : availableSize.Width;
        return new Size(width, MonthLabels + 7 * CellFor(width));
    }

    private Rect CellRect(DateOnly date, double cell)
    {
        int index = date.DayNumber - GridStart.DayNumber;
        return new Rect(DayLabels + index / 7 * cell + 1, MonthLabels + index % 7 * cell + 1, cell - 3, cell - 3);
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Bounds.Width <= DayLabels)
        {
            return;
        }

        double cell = CellFor(Bounds.Width);
        var muted = Brush("PbTextMutedBrush");
        var track = Brush("PbSurface3Brush");
        var accent = ColorOf("PbAccentColor");
        var data = Data;
        int max = data is { Count: > 0 } ? data.Values.Max() : 0;
        var format = CultureInfo.CurrentCulture.DateTimeFormat;

        for (int day = 1; day < 7; day += 2)
        {
            var label = Text(format.AbbreviatedDayNames[day], muted);
            context.DrawText(label, new Point(0, MonthLabels + day * cell + (cell - label.Height) / 2));
        }

        double lastLabelRight = 0;
        for (int week = 0; week < Weeks; week++)
        {
            var first = GridStart.AddDays(week * 7);
            if (first.Day <= 7)
            {
                var label = Text(format.AbbreviatedMonthNames[first.Month - 1], muted);
                double x = DayLabels + week * cell;
                if (x >= lastLabelRight && x + label.Width <= Bounds.Width)
                {
                    context.DrawText(label, new Point(x, 0));
                    lastLabelRight = x + label.Width + 4;
                }
            }
        }

        var ink = new Pen(Brush("PbTextBrush"), 1);
        for (var date = GridStart; date <= TodayDate; date = date.AddDays(1))
        {
            int count = data is not null && data.TryGetValue(date, out int c) ? c : 0;
            IBrush fill = count == 0 ? track : new SolidColorBrush(accent, max <= 1 ? 1.0 : 0.3 + 0.7 * count / max);
            var rect = CellRect(date, cell);
            context.DrawRectangle(fill, null, rect, 2, 2);
            if (date == _hover || (IsFocused && date == _cursor))
            {
                context.DrawRectangle(null, ink, rect.Inflate(0.5), 2, 2);
            }
        }
    }

    private DateOnly? DateAt(Point p)
    {
        double cell = CellFor(Bounds.Width);
        if (p.X < DayLabels || p.Y < MonthLabels)
        {
            return null;
        }

        int week = (int)((p.X - DayLabels) / cell);
        int day = (int)((p.Y - MonthLabels) / cell);
        if (week >= Weeks || day >= 7)
        {
            return null;
        }

        var date = GridStart.AddDays(week * 7 + day);
        return date > TodayDate ? null : date;
    }

    private string Describe(DateOnly date)
    {
        int count = Data is not null && Data.TryGetValue(date, out int c) ? c : 0;
        string name = date.ToString("ddd d MMM", CultureInfo.CurrentCulture);
        return count == 0 ? $"{name}\nNo reading" : $"{name}\n{count:N0} {(count == 1 ? "reading event" : "reading events")}";
    }

    protected override string? TipAt(Point point) => DateAt(point) is { } date ? Describe(date) : null;

    protected override void OnHoverChanged(Point? point)
    {
        var date = point is { } p ? DateAt(p) : null;
        if (date != _hover)
        {
            _hover = date;
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Left && DateAt(e.GetPosition(this)) is { } date)
        {
            _cursor = date;
            Open();
            e.Handled = true;
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        _cursor ??= TodayDate;
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var at = _cursor ?? TodayDate;
        int step = e.Key switch { Key.Left => -7, Key.Right => 7, Key.Up => -1, Key.Down => 1, _ => 0 };
        if (step != 0)
        {
            var next = at.AddDays(step);
            if (next >= GridStart && next <= TodayDate)
            {
                _cursor = next;
                AutomationProperties.SetName(this, Describe(next));
                ShowTip(Describe(next));
                InvalidateVisual();
                e.Handled = true;
            }
        }
        else if (e.Key is Key.Enter or Key.Space)
        {
            _cursor = at;
            Open();
            e.Handled = true;
        }
    }

    private void Open()
    {
        if (_cursor is { } date && OpenCommand is { } command)
        {
            ShowTip(null);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => command.Execute(date));
        }
    }
}
