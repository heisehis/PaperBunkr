using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public sealed class BulkSpanConverter : IValueConverter
{
    public static readonly BulkSpanConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => 1;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
