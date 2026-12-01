using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Data.Converters;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public sealed class CaptionLineConverter : IMultiValueConverter
{
    public static readonly CaptionLineConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 2 || values[0] is not IssueListSortField field || ListLayoutText.RowOf(values[1]) is not { } row)
        {
            return null;
        }

        return ListLayoutText.Field(field, row);
    }
}

public sealed class TileSecondLineConverter : IMultiValueConverter
{
    public static readonly TileSecondLineConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count < 2 || values[0] is not IReadOnlyList<TileTextElement> elements)
        {
            return null;
        }

        return ListLayoutText.TileSecondLine(elements, values[1]);
    }
}

public static class ListLayoutText
{
    public static IssueListRow? RowOf(object? item) => item switch
    {
        IssueListRow row => row,
        SeriesCardSample card => card.RepresentativeRow,
        _ => null,
    };

    public static string? Field(IssueListSortField field, IssueListRow row) =>
        IssueListFieldCatalog.SortFields.TryGetValue(field, out var descriptor) ? descriptor.Display?.Invoke(row) : null;

    public static string TileSecondLine(IReadOnlyList<TileTextElement> elements, object? item)
    {
        var parts = new List<string>();
        foreach (var element in elements)
        {
            string? text = element switch
            {
                TileTextElement.Title => null,
                TileTextElement.Series => item is IssueListRow row ? row.SeriesName : null,
                TileTextElement.Summary => item is SeriesCardSample card ? card.Sub : null,
                _ => Enum.TryParse<IssueListSortField>(element.ToString(), out var field) && RowOf(item) is { } fieldRow
                    ? Field(field, fieldRow)
                    : null,
            };

            if (!string.IsNullOrWhiteSpace(text))
            {
                parts.Add(text);
            }
        }

        return string.Join(" · ", parts);
    }
}
