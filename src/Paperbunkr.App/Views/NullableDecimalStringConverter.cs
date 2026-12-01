using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public sealed class NullableDecimalStringConverter : IValueConverter
{
    public static readonly NullableDecimalStringConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal d)
            ? d
            : (decimal?)null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            decimal d => decimal.Truncate(d).ToString(CultureInfo.InvariantCulture),
            _ => string.Empty,
        };
}
