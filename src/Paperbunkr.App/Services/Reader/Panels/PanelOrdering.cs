using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services.Reader.Panels;

public static class PanelOrdering
{
    public const double SameColumnTolerance = 0.04;

    public const double RowOverlap = 0.5;

    public static IReadOnlyList<PanelRect> Sort(IEnumerable<PanelRect> panels, bool rightToLeft) =>
        Rows(panels).SelectMany(row => SortRow(row, rightToLeft)).ToList();

    public static List<List<PanelRect>> Rows(IEnumerable<PanelRect> panels)
    {
        var remaining = panels.OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
        var rows = new List<List<PanelRect>>();
        while (remaining.Count > 0)
        {
            var seed = remaining[0];
            var row = remaining.Where(p => p.Equals(seed) || SharesRow(seed, p)).ToList();
            remaining.RemoveAll(row.Contains);
            rows.Add(row);
        }

        return rows;
    }

    private static bool SharesRow(PanelRect a, PanelRect b)
    {
        double overlap = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
        return overlap >= RowOverlap * Math.Min(a.Height, b.Height);
    }

    private static IEnumerable<PanelRect> SortRow(List<PanelRect> row, bool rightToLeft)
    {
        var columns = new List<List<PanelRect>>();
        foreach (var p in row.OrderBy(p => rightToLeft ? -p.Right : p.X))
        {
            var column = columns.FirstOrDefault(c => Math.Abs(Edge(c[0], rightToLeft) - Edge(p, rightToLeft)) <= SameColumnTolerance);
            if (column is null)
            {
                columns.Add([p]);
            }
            else
            {
                column.Add(p);
            }
        }

        return columns.SelectMany(c => c.OrderBy(p => p.Y));
    }

    private static double Edge(PanelRect p, bool rightToLeft) => rightToLeft ? p.Right : p.X;
}
