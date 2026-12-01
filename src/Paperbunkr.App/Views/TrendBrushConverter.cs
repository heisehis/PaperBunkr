using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

public sealed class TrendBrushConverter : IValueConverter
{
    public static readonly TrendBrushConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string key = value is true ? "PbSuccessBrush" : "PbDangerBrush";
        return Application.Current?.TryGetResource(key, null, out var brush) == true && brush is IBrush b
            ? b
            : Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
