using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

public sealed class SpotlightAccentToBrushConverter : IValueConverter
{
    public static readonly SpotlightAccentToBrushConverter Instance = new();

    private const double BlendOpacity = 0.42;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        new SolidColorBrush(value is Color color ? color : Colors.Transparent, BlendOpacity);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
