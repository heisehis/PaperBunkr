using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

public sealed class AccentColorToBackgroundTintConverter : IValueConverter
{
    public static readonly AccentColorToBackgroundTintConverter Instance = new();

    private const byte TintAlpha = 0x2E;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out var color))
        {
            return new SolidColorBrush(Color.FromArgb(TintAlpha, color.R, color.G, color.B));
        }

        return Application.Current?.TryGetResource("PbAccentSoftBrush", null, out var fallback) == true && fallback is IBrush brush
            ? brush
            : Brushes.Transparent;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
