using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public sealed class HighlightColorConverter : IValueConverter
{
    public static readonly HighlightColorConverter Instance = new();

    public static Color ColorOf(BookHighlightColor color)
    {
        (string key, string fallback) = color switch
        {
            BookHighlightColor.Yellow => ("PbHighlightYellowColor", "#FFD54F"),
            BookHighlightColor.Green => ("PbHighlightGreenColor", "#81C784"),
            BookHighlightColor.Blue => ("PbHighlightBlueColor", "#64B5F6"),
            _ => ("PbHighlightPinkColor", "#F06292"),
        };
        return Application.Current?.TryGetResource(key, null, out object? found) == true && found is Color token ? token : Color.Parse(fallback);
    }

    public static string CssRgba(BookHighlightColor color, double alpha)
    {
        var c = ColorOf(color);
        return string.Create(CultureInfo.InvariantCulture, $"rgba({c.R}, {c.G}, {c.B}, {alpha})");
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is BookHighlightColor color ? new SolidColorBrush(ColorOf(color)) : Brushes.Gray;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
