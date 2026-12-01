using System;
using System.Globalization;
using Avalonia.Data.Converters;
using FluentIcons.Common;

namespace Paperbunkr.App.Views;

public sealed class BoolToIconVariantConverter : IValueConverter
{
    public static readonly BoolToIconVariantConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? IconVariant.Filled : IconVariant.Regular;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
