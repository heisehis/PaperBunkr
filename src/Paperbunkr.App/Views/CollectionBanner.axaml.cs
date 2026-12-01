using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public partial class CollectionBanner : UserControl
{
    public CollectionBanner()
    {
        InitializeComponent();
    }
}

public sealed class BannerMoreLessConverter : IValueConverter
{
    public static readonly BannerMoreLessConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? "Show less" : "Show more";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
