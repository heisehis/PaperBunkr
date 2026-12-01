using System;
using System.Globalization;
using Avalonia.Data.Converters;
using FluentIcons.Common;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public sealed class ReadingModeIconConverter : IValueConverter
{
    public static readonly ReadingModeIconConverter Instance = new();

    internal static Symbol SymbolFor(ReadingMode mode) => mode switch
    {
        ReadingMode.RightToLeft or ReadingMode.HorizontalContinuousRightToLeft => Symbol.ArrowLeft,
        ReadingMode.TopToBottom or ReadingMode.VerticalContinuous or ReadingMode.Webtoon => Symbol.ArrowDown,
        _ => Symbol.ArrowRight,
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        SymbolFor(value is ReadingMode mode ? mode : ReadingMode.LeftToRight);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
