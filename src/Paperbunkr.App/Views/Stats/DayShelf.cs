using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Views.Stats;

public sealed class DayShelf : ChartBase
{
    public static readonly StyledProperty<IReadOnlyList<ReadingDay>?> DaysProperty =
        AvaloniaProperty.Register<DayShelf, IReadOnlyList<ReadingDay>?>(nameof(Days));

    public static readonly StyledProperty<ICommand?> OpenCommandProperty =
        AvaloniaProperty.Register<DayShelf, ICommand?>(nameof(OpenCommand));

    private const double Board = 3;
    private const double Lift = 6;

    private int _cursor = -1;
    private int _hover = -1;

    static DayShelf()
    {
        AffectsRender<DayShelf>(DaysProperty);
        FocusableProperty.OverrideDefaultValue<DayShelf>(true);
    }

    public DayShelf() => Cursor = new Cursor(StandardCursorType.Hand);

    public IReadOnlyList<ReadingDay>? Days { get => GetValue(DaysProperty); set => SetValue(DaysProperty, value); }

    public ICommand? OpenCommand { get => GetValue(OpenCommandProperty); set => SetValue(OpenCommandProperty, value); }

    internal int CursorIndex => _cursor;

    private double Band => Days is { Count: > 0 } days ? Bounds.Width / days.Count : 0;

    private static string Describe(ReadingDay day)
    {
        string date = day.Date.ToString("ddd d MMM", CultureInfo.CurrentCulture);
        if (day.Items == 0)
        {
            return $"{date}\nNo reading";
        }

        string pages = day.Pages == 1 ? "1 page" : $"{day.Pages:N0} pages";
        string items = day.Items == 1 ? "1 item" : $"{day.Items:N0} items";
        string finished = day.Finished > 0 ? $" · {day.Finished:N0} finished" : string.Empty;
        return $"{date}\n{pages} · {items}{finished}";
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Days is not { Count: > 0 } days || Bounds.Width <= 0)
        {
            return;
        }

        double band = Band;
        double gap = band > 4 ? 2 : band > 2 ? 1 : 0;
        double room = Math.Max(0, Bounds.Height - Board - Lift);
        double max = Math.Max(1, days.Max(d => d.Pages));
        var finished = Brush("PbAccentBrush");
        var read = Brush("PbBadgeBrush");
        var idle = Brush("PbControlBorderBrush");
        var ink = Brush("PbTextBrush");

        for (int i = 0; i < days.Count; i++)
        {
            var day = days[i];
            double width = Math.Max(1, band - gap);
            double x = i * band;
            double height = day.Items == 0 ? 5 : 14 + (room - 14) * Math.Sqrt(day.Pages / max);
            bool lifted = i == _hover || (IsFocused && i == _cursor);
            double y = Bounds.Height - Board - height - (lifted ? Lift : 0);
            IBrush fill = day.Finished > 0 ? finished : day.Items > 0 ? read : idle;
            double radius = Math.Min(3, width / 2);
            using (context.PushOpacity(day.Items == 0 ? 0.5 : 1))
            {
                context.DrawRectangle(fill, null, new RoundedRect(new Rect(x, y, width, height), radius, radius, 0, 0));
            }

            if (i == days.Count - 1 || lifted)
            {
                context.DrawRectangle(null, new Pen(ink, 1), new Rect(x - 0.5, y - 0.5, width + 1, height + 1), radius, radius);
            }
        }

        context.FillRectangle(Brush("PbBorderBrush"), new Rect(0, Bounds.Height - Board, Bounds.Width, Board));
    }

    private int IndexAt(Point p)
    {
        if (Days is not { Count: > 0 } days || p.X < 0 || p.X >= Bounds.Width)
        {
            return -1;
        }

        return Math.Min(days.Count - 1, (int)(p.X / Band));
    }

    protected override string? TipAt(Point point)
    {
        int index = IndexAt(point);
        return index < 0 ? null : Describe(Days![index]);
    }

    protected override void OnHoverChanged(Point? point)
    {
        int index = point is { } p ? IndexAt(p) : -1;
        if (index != _hover)
        {
            _hover = index;
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        int index = IndexAt(e.GetPosition(this));
        if (e.InitialPressMouseButton == MouseButton.Left && index >= 0)
        {
            MoveTo(index);
            Open();
            e.Handled = true;
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (_cursor < 0 && Days is { Count: > 0 } days)
        {
            MoveTo(days.Count - 1);
        }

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
        if (Days is not { Count: > 0 } days || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        int at = _cursor < 0 ? days.Count - 1 : _cursor;
        switch (e.Key)
        {
            case Key.Left:
                MoveTo(Math.Max(0, at - 1));
                e.Handled = true;
                break;
            case Key.Right:
                MoveTo(Math.Min(days.Count - 1, at + 1));
                e.Handled = true;
                break;
            case Key.Enter:
            case Key.Space:
                Open();
                e.Handled = true;
                break;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DaysProperty)
        {
            _cursor = -1;
            _hover = -1;
            AutomationProperties.SetName(this, "Pages read per day. Left and right arrows move, Enter shows the day.");
        }
    }

    private void MoveTo(int index)
    {
        _cursor = index;
        if (Days is { } days && index >= 0 && index < days.Count)
        {
            AutomationProperties.SetName(this, Describe(days[index]));
            if (IsFocused)
            {
                ShowTip(Describe(days[index]));
            }
        }

        InvalidateVisual();
    }

    private void Open()
    {
        if (Days is { } days && _cursor >= 0 && _cursor < days.Count && OpenCommand is { } command)
        {
            var date = days[_cursor].Date;
            ShowTip(null);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => command.Execute(date));
        }
    }
}
