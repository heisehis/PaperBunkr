using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ListLayoutColumn(IssueListSortField Field, bool Visible = true, double Width = 150);

public enum TileTextElement
{
    Title,
    Series,
    Summary,
    Number,
    Volume,
    Publisher,
    Imprint,
    Year,
    Writer,
    Genre,
    Format,
    Language,
    AgeRating,
    PageCount,
    Added,
    Released,
    Rating,
    ReadPercentage,
    FileSize,
    StoryArc,
}

public sealed record ListLayoutState(
    IReadOnlyList<ListLayoutColumn>? Columns = null,
    LibraryViewMode ViewMode = LibraryViewMode.PosterGrid,
    LibraryGridCoverFit CoverFit = LibraryGridCoverFit.Poster,
    IReadOnlyList<IssueListSortField>? CaptionFields = null,
    bool HideCaptions = false,
    IReadOnlyList<TileTextElement>? TileElements = null,
    IssueListSortField SortField = IssueListSortField.Added,
    SortDirection SortDirection = SortDirection.Descending,
    IssueListGroupField GroupField = IssueListGroupField.None,
    int? SortVirtualTagId = null,
    int? GroupVirtualTagId = null)
{
    public const int MaxCaptionLines = 3;

    public static readonly IReadOnlyList<TileTextElement> DefaultTileElements =
        new[] { TileTextElement.Title, TileTextElement.Series, TileTextElement.Summary };
}

public static class ListLayoutStateJson
{
    public static string Serialize(ListLayoutState state) => WorkspaceStateJson.Serialize(state);

    public static ListLayoutState Deserialize(string? json) => Normalize(WorkspaceStateJson.DeserializeListLayout(json));

    public static ListLayoutState Normalize(ListLayoutState state)
    {
        var columns = state.Columns;
        if (columns is not null)
        {
            var eligible = IssueListFieldCatalog.ColumnFields.Select(d => d.Field).ToHashSet();
            var seen = new HashSet<IssueListSortField>();
            var kept = new List<ListLayoutColumn>();
            foreach (var column in columns)
            {
                if (column is not null && eligible.Contains(column.Field) && seen.Add(column.Field))
                {
                    kept.Add(column with { Width = ClampWidth(column.Width) });
                }
            }

            columns = kept.Any(c => c.Visible) ? kept : null;
        }

        var captions = state.CaptionFields?
            .Where(f => IssueListFieldCatalog.SortFields.TryGetValue(f, out var d) && d.Display is not null)
            .Take(ListLayoutState.MaxCaptionLines)
            .ToList();

        var tiles = state.TileElements?.Where(e => Enum.IsDefined(e)).Distinct().ToList();

        return state with { Columns = columns, CaptionFields = captions, TileElements = tiles };
    }

    public const double MinColumnWidth = 24;
    public const double MaxColumnWidth = 800;

    public static double ClampWidth(double width) =>
        double.IsNaN(width) ? 150 : Math.Clamp(width, MinColumnWidth, MaxColumnWidth);
}
