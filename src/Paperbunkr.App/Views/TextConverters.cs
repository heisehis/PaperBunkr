using System.Globalization;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public static class TextConverters
{
    public static readonly IValueConverter Upper =
        new FuncValueConverter<string?, string?>(text => text?.ToUpper(CultureInfo.CurrentCulture));
}
