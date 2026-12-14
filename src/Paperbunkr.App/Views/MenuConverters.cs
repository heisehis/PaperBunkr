using System.Linq;
using Avalonia.Data.Converters;

namespace Paperbunkr.App.Views;

public static class MenuConverters
{
    public static readonly IMultiValueConverter AreEqual =
        new FuncMultiValueConverter<object?, bool>(values =>
        {
            var pair = values.Take(2).ToList();
            return pair.Count == 2 && Equals(pair[0], pair[1]);
        });
}
