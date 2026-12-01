using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.Views;

public sealed class ReaderTextureSwatchConverter : IValueConverter
{
    public static readonly ReaderTextureSwatchConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if ((parameter ?? value) is not string id)
        {
            return Brushes.Transparent;
        }

        try
        {
            var bitmap = ReaderBackgroundTextures.LoadBitmap(id);
            return new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill }.ToImmutable();
        }
        catch (Exception)
        {
            return Brushes.Transparent;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
