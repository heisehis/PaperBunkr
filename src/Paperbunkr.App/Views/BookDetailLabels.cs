using System.Globalization;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public static class BookDetailLabels
{
    public static readonly IValueConverter SynopsisToggle =
        new FuncValueConverter<bool, string>(expanded => expanded ? "Show less" : "Show more");

    public static readonly IValueConverter Upper =
        new FuncValueConverter<string?, string>(text => (text ?? string.Empty).ToUpper(CultureInfo.CurrentCulture));
}
