using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ViewGroup<T>(string Header, IReadOnlyList<T> Items);

public sealed record IssueListSortGroupSpec(
    IssueListSortFieldDescriptor RowSort,
    IssueListGroupFieldDescriptor? RowGroup,
    IssueListSortFieldDescriptor CardSort,
    IssueListGroupFieldDescriptor? CardGroup,
    SortDirection Direction,
    bool IsGrouped)
{
    public List<IssueListRow> SortRows(List<IssueListRow> rows)
    {
        var result = rows.ToList();
        result.Sort(RowSort.Compare);
        if (Direction == SortDirection.Descending)
        {
            result.Reverse();
        }

        return result;
    }

    public IReadOnlyList<ViewGroup<IssueListRow>> GroupRows(List<IssueListRow> sortedRows)
    {
        if (RowGroup is null)
        {
            return Array.Empty<ViewGroup<IssueListRow>>();
        }

        return sortedRows
            .GroupBy(RowGroup.GroupKey)
            .OrderBy(g => g.Key, Comparer<string>.Create(RowGroup.GroupOrder))
            .Select(g => new ViewGroup<IssueListRow>(g.Key, g.ToList()))
            .ToList();
    }

    public List<SeriesCardSample> SortCards(List<SeriesCardSample> cards)
    {
        var result = cards.ToList();
        result.Sort((a, b) => CardSort.Compare(a.RepresentativeRow, b.RepresentativeRow));
        if (Direction == SortDirection.Descending)
        {
            result.Reverse();
        }

        return result;
    }

    public IReadOnlyList<ViewGroup<SeriesCardSample>> GroupCards(List<SeriesCardSample> sortedCards)
    {
        if (CardGroup is null)
        {
            return Array.Empty<ViewGroup<SeriesCardSample>>();
        }

        return sortedCards
            .GroupBy(c => CardGroup.GroupKey(c.RepresentativeRow))
            .OrderBy(g => g.Key, Comparer<string>.Create(CardGroup.GroupOrder))
            .Select(g => new ViewGroup<SeriesCardSample>(g.Key, g.ToList()))
            .ToList();
    }
}
