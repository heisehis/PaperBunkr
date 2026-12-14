using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public sealed class DetailsCellConverter : IMultiValueConverter
{
    public static readonly DetailsCellConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 2 || values[0] is not IssueListSortField field || values[1] is not IssueListRow row)
        {
            return null;
        }

        return IssueListFieldCatalog.SortFields.TryGetValue(field, out var descriptor)
            ? descriptor.Display?.Invoke(row)
            : null;
    }
}

public sealed class DetailsSortGlyphConverter : IMultiValueConverter
{
    public static readonly DetailsSortGlyphConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 3 || values[0] is not IssueListSortField field || values[1] is not IssueListSortField active
            || values[2] is not SortDirection direction || field != active)
        {
            return string.Empty;
        }

        return direction == SortDirection.Ascending ? " ↑" : " ↓";
    }
}

public static class DetailsCellConverters
{
    public static readonly IValueConverter NextUpThickness =
        new FuncValueConverter<bool, Avalonia.Thickness>(next => new Avalonia.Thickness(next ? 2 : 0));
}
