using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Views;

public sealed class CoverImageConverter : IValueConverter
{
    public static readonly CoverImageConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string stem ? CoverImageCache.Get(stem) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class BookCoverImageConverter : IValueConverter
{
    public static readonly BookCoverImageConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string stem ? BookCoverImageCache.Get(stem) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
