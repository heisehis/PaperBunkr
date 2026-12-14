using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels.EntityPages;

public sealed record YearColumn(string Label, int Count, double BarHeight)
{
    public string Tip => $"{Label} · {Count:N0}";
}

public sealed record YearChartModel(IReadOnlyList<YearColumn> Columns, string FirstLabel, string LastLabel, string Note)
{
    public const double Height = 64;
    public static readonly YearChartModel Empty = new(System.Array.Empty<YearColumn>(), string.Empty, string.Empty, string.Empty);
    public bool HasColumns => Columns.Count > 0;
    public bool HasNote => Note.Length > 0;
    public int ColumnCount => System.Math.Max(1, Columns.Count);

    public static YearChartModel From(IReadOnlyList<EntityPageYear> years)
    {
        var dated = years.Where(y => y.Year is not null).OrderBy(y => y.Year).ToList();
        int undated = years.Where(y => y.Year is null).Sum(y => y.Count);
        if (dated.Count == 0) return Empty with { Note = undated > 0 ? $"{undated:N0} undated" : string.Empty };
        int max = dated.Max(y => y.Count);
        var columns = dated.Select(y => new YearColumn(y.Year!.Value.ToString(), y.Count, System.Math.Max(2, Height * y.Count / max))).ToList();
        return new YearChartModel(columns, columns[0].Label, columns.Count > 1 ? columns[^1].Label : string.Empty, undated > 0 ? $"{undated:N0} undated" : string.Empty);
    }
}

public sealed record EntityPosterItem(int Id, string Title, string Caption, string? CoverKey, double? Progress, ICommand OpenCommand, bool IsSeries = false, bool IsRead = false)
{
    public bool HasProgress => Progress is not null;
    public double ProgressPercent => (Progress ?? 0) * 100;
}

public sealed record CareerRunItem(string Series, string Subtitle, string ReadLabel, double Start, double End, bool IsWriter, ICommand ReadCommand, ICommand SaveCommand)
{
    public string Tip => $"{Series} · {Subtitle}";
}
