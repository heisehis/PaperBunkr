using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public sealed class ParagraphBottomMarginConverter : IValueConverter
{
    public static readonly ParagraphBottomMarginConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        new Thickness(0, 0, 0, value is double d ? d : 10);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class PageMarginConverter : IValueConverter
{
    public static readonly PageMarginConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double margin = value is double d ? d : 40;
        return new Thickness(margin, 70, margin, 60);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
