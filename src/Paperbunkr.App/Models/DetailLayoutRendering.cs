using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public static class DetailLayoutRendering
{
    public static string FieldText(IssueListSortField field, IssueListRow row)
    {
        string? text = ListLayoutText.Field(field, row);
        if (field == IssueListSortField.Number)
        {
            return string.IsNullOrWhiteSpace(text) ? "#?" : $"#{text}";
        }

        return text ?? string.Empty;
    }

    public static IReadOnlyList<string> CaptionLines(DetailListLayoutState state, IssueListRow? row)
    {
        if (state.HideCaptions || row is null)
        {
            return Array.Empty<string>();
        }

        return (state.CaptionFields ?? DetailListLayoutState.ComicDefault.CaptionFields!)
            .Select(field => FieldText(field, row))
            .ToList();
    }

    public static (string? Headline, string SecondLine) CardText(DetailListLayoutState state, IssueListRow? row, bool inProgress)
    {
        var elements = state.CardElements ?? DetailListLayoutState.ComicDefault.CardElements!;
        if (row is null)
        {
            return (null, string.Empty);
        }

        string? headline = elements.Contains(TileTextElement.Title) ? row.Title : null;
        var parts = new List<string>();
        foreach (var element in elements)
        {
            string? text = element switch
            {
                TileTextElement.Title or TileTextElement.Summary => null,
                TileTextElement.Series => row.SeriesName,
                TileTextElement.Number => FieldText(IssueListSortField.Number, row),
                _ => Enum.TryParse<IssueListSortField>(element.ToString(), out var field) ? ListLayoutText.Field(field, row) : null,
            };

            if (!string.IsNullOrWhiteSpace(text))
            {
                parts.Add(text);
            }
        }

        if (inProgress && !elements.Contains(TileTextElement.ReadPercentage) && elements.Contains(TileTextElement.Number))
        {
            parts.Add($"{row.ReadPercentage:0}%");
        }

        return (headline, string.Join(" · ", parts));
    }

    public static IEnumerable<DetailListHeaderCell> HeaderCells(IEnumerable<DetailListColumn> columns, bool manga) =>
        columns.Where(c => c.Visible).Select(c => new DetailListHeaderCell
        {
            Field = c.Field,
            Header = DetailColumnKeys.DisplayName(c.Field, manga),
            Width = c.Width,
        });

    public static DetailListCell? CatalogCell(DetailListColumn column, IssueListRow? row, bool manga)
    {
        if (DetailColumnKeys.CatalogField(column.Field) is not { } field)
        {
            return null;
        }

        string text = row is null ? string.Empty : FieldText(field, row);
        return new DetailListCell(column.Field, text, column.Width, DetailListFieldKind.Text, DetailColumnKeys.DisplayName(column.Field, manga));
    }

    public static Comparison<IssueListRow> Comparer(IssueListSortField field, int? virtualTagId, SortDirection direction,
        IReadOnlyList<VirtualTagDefinition> virtualTags)
    {
        Comparison<IssueListRow> primary = field == IssueListSortField.VirtualTag
            ? virtualTags.FirstOrDefault(t => t.Id == virtualTagId) is { } tag
                ? IssueListFieldCatalog.BuildVirtualTagSortDescriptor(tag).Compare
                : IssueListFieldCatalog.SortFields[IssueListSortField.Number].Compare
            : IssueListFieldCatalog.SortFields.TryGetValue(field, out var descriptor)
                ? descriptor.Compare
                : IssueListFieldCatalog.SortFields[IssueListSortField.Number].Compare;
        var number = IssueListFieldCatalog.SortFields[IssueListSortField.Number].Compare;
        int sign = direction == SortDirection.Descending ? -1 : 1;
        return (a, b) =>
        {
            int result = primary(a, b);
            return sign * (result != 0 ? result : number(a, b));
        };
    }

    public static IssueListGroupFieldDescriptor? Grouping(string groupBy, IReadOnlyList<VirtualTagDefinition> virtualTags)
    {
        if (DetailGrouping.FieldOf(groupBy) is { } field)
        {
            return IssueListFieldCatalog.GroupFields[field];
        }

        return DetailGrouping.VirtualTagOf(groupBy) is { } id && virtualTags.FirstOrDefault(t => t.Id == id) is { } tag
            ? IssueListFieldCatalog.BuildVirtualTagGroupDescriptor(tag)
            : null;
    }

    public static (double Width, double Height) CoverSize(LibraryGridCoverFit fit, double baseWidth, double baseHeight, double aspect) => fit switch
    {
        LibraryGridCoverFit.Tiles => (Math.Round(baseWidth * 0.74), Math.Round(baseHeight * 0.74)),
        LibraryGridCoverFit.Panorama => (Math.Clamp(Math.Round(baseHeight * aspect), baseWidth * 0.6, baseWidth * 2.2), baseHeight),
        _ => (baseWidth, baseHeight),
    };
}
