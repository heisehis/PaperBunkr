using System;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using FluentIcons.Avalonia;
using FluentIcons.Common;

namespace Paperbunkr.App.Behaviors;

public static class TextSpinner
{
    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("Enabled", typeof(TextSpinner));

    public static readonly AttachedProperty<decimal> MinimumProperty =
        AvaloniaProperty.RegisterAttached<TextBox, decimal>("Minimum", typeof(TextSpinner), 0);

    public static readonly AttachedProperty<decimal> MaximumProperty =
        AvaloniaProperty.RegisterAttached<TextBox, decimal>("Maximum", typeof(TextSpinner), int.MaxValue);

    public static readonly AttachedProperty<decimal> StepProperty =
        AvaloniaProperty.RegisterAttached<TextBox, decimal>("Step", typeof(TextSpinner), 1);

    public static readonly AttachedProperty<bool> ClampTypedProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("ClampTyped", typeof(TextSpinner));

    public static void SetClampTyped(TextBox t, bool v) => t.SetValue(ClampTypedProperty, v);
    public static bool GetClampTyped(TextBox t) => t.GetValue(ClampTypedProperty);

    public static void SetEnabled(TextBox t, bool v) => t.SetValue(EnabledProperty, v);
    public static bool GetEnabled(TextBox t) => t.GetValue(EnabledProperty);
    public static void SetMinimum(TextBox t, decimal v) => t.SetValue(MinimumProperty, v);
    public static decimal GetMinimum(TextBox t) => t.GetValue(MinimumProperty);
    public static void SetMaximum(TextBox t, decimal v) => t.SetValue(MaximumProperty, v);
    public static decimal GetMaximum(TextBox t) => t.GetValue(MaximumProperty);
    public static void SetStep(TextBox t, decimal v) => t.SetValue(StepProperty, v);
    public static decimal GetStep(TextBox t) => t.GetValue(StepProperty);

    static TextSpinner()
    {
        EnabledProperty.Changed.AddClassHandler<TextBox>(OnEnabledChanged);
        ClampTypedProperty.Changed.AddClassHandler<TextBox>((box, e) =>
        {
            box.LostFocus -= OnClampLostFocus;
            if (e.NewValue is true)
            {
                box.LostFocus += OnClampLostFocus;
            }
        });
    }

    private static void OnEnabledChanged(TextBox box, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            box.InnerRightContent = BuildSpinner(box);
        }
        else if (e.OldValue is true && box.InnerRightContent is Control { Tag: SpinnerTag })
        {
            box.InnerRightContent = null;
        }
    }

    private static void OnClampLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (sender is TextBox box)
        {
            string? clamped = ClampWholeNumber(box.Text, GetMinimum(box), GetMaximum(box));
            if (clamped is not null)
            {
                box.Text = clamped;
            }
        }
    }

    public static string? ClampWholeNumber(string? text, decimal min, decimal max)
    {
        if (!decimal.TryParse(text?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value))
        {
            return null;
        }

        decimal clamped = Clamp(value, min, max);
        return clamped == value ? null : clamped.ToString(CultureInfo.InvariantCulture);
    }

    private sealed class SpinnerTag { }

    private static Control BuildSpinner(TextBox box)
    {
        var up = new RepeatButton
        {
            Classes = { "textSpinner" },
            Content = new SymbolIcon { Symbol = Symbol.ChevronUp },
            [AutomationProperties.NameProperty] = "Increase",
        };
        var down = new RepeatButton
        {
            Classes = { "textSpinner" },
            Content = new SymbolIcon { Symbol = Symbol.ChevronDown },
            [AutomationProperties.NameProperty] = "Decrease",
        };
        up.Click += (_, _) => Nudge(box, GetStep(box));
        down.Click += (_, _) => Nudge(box, -GetStep(box));

        var divider = new Border { Classes = { "textSpinnerDivider" } };

        return new Border
        {
            Tag = new SpinnerTag(),
            Classes = { "textSpinnerContainer" },
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Children = { up, divider, down },
            },
        };
    }

    internal static void Nudge(TextBox box, decimal delta)
    {
        box.Text = Step(box.Text ?? string.Empty, delta, GetMinimum(box), GetMaximum(box));

        box.CaretIndex = box.Text?.Length ?? 0;
    }

    public static string Step(string text, decimal delta, decimal min, decimal max)
    {
        string trimmed = text.Trim();

        if (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal whole))
        {
            return Clamp(whole + delta, min, max).ToString(CultureInfo.InvariantCulture);
        }

        int intDelta = (int)delta;
        int end = trimmed.Length;
        while (end > 0 && char.IsDigit(trimmed[end - 1]))
        {
            end--;
        }
        if (end < trimmed.Length)
        {
            long bumped = Clamp(long.Parse(trimmed[end..], CultureInfo.InvariantCulture) + intDelta, (long)min, (long)max);
            return trimmed[..end] + bumped.ToString(CultureInfo.InvariantCulture);
        }

        int start = 0;
        while (start < trimmed.Length && char.IsDigit(trimmed[start]))
        {
            start++;
        }
        if (start > 0)
        {
            long bumped = Clamp(long.Parse(trimmed[..start], CultureInfo.InvariantCulture) + intDelta, (long)min, (long)max);
            return bumped.ToString(CultureInfo.InvariantCulture) + trimmed[start..];
        }

        return (min == 0 ? 1 : min).ToString(CultureInfo.InvariantCulture);
    }

    private static long Clamp(long value, long min, long max) => Math.Max(min, Math.Min(max, value));

    private static decimal Clamp(decimal value, decimal min, decimal max) => Math.Max(min, Math.Min(max, value));
}
