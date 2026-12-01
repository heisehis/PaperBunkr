using System;
using System.Globalization;
using Avalonia.Data.Converters;
using FluentIcons.Common;

namespace Paperbunkr.App.Views;

public sealed class PauseResumeIconConverter : IValueConverter
{
    public static readonly PauseResumeIconConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Symbol.Play : Symbol.Pause;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class PauseResumeLabelConverter : IValueConverter
{
    public static readonly PauseResumeLabelConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? "Resume all" : "Pause all";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
