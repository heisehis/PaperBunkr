using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public sealed class UpperConverter : IValueConverter
{
    public static readonly UpperConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string)?.ToUpper(culture);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
