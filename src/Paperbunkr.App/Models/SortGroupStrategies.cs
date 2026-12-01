using System;
using cYo.Common.Text;

namespace Paperbunkr.App.Models;

public static class SortStrategies
{
    public static Comparison<IssueListRow> CaseInsensitiveString(Func<IssueListRow, string?> get) =>
        (a, b) => string.Compare(get(a), get(b), StringComparison.OrdinalIgnoreCase);

    public static Comparison<IssueListRow> NaturalString(Func<IssueListRow, string?> get, bool ignoreArticles)
    {
        var mode = ExtendedStringComparison.IgnoreCase | (ignoreArticles ? ExtendedStringComparison.IgnoreArticles : 0);
        return (a, b) => ExtendedStringComparer.Compare(get(a)?.Trim(), get(b)?.Trim(), mode);
    }

    public static Comparison<IssueListRow> Numeric<T>(Func<IssueListRow, T?> get) where T : struct, IComparable<T> =>
        (a, b) => Nullable.Compare(get(a), get(b));

    public static Comparison<IssueListRow> Date(Func<IssueListRow, DateTime?> get) =>
        (a, b) => Nullable.Compare(get(a), get(b));

    public static Comparison<IssueListRow> Boolean(Func<IssueListRow, bool> get) =>
        (a, b) => get(a).CompareTo(get(b));

    public static Comparison<IssueListRow> IssueNumber() =>
        (a, b) => Nullable.Compare(a.NumberSortKey, b.NumberSortKey);
}

public static class GroupStrategies
{
    public static (Func<IssueListRow, string> Key, Comparison<string> Order) Alphabetical(Func<IssueListRow, string?> get, string fallback = "Unknown") =>
        (row => string.IsNullOrWhiteSpace(get(row)) ? fallback : get(row)!,
         (a, b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase));

    public static (Func<IssueListRow, string> Key, Comparison<string> Order) NumericBucket(Func<IssueListRow, int?> get) =>
        (row => get(row)?.ToString() ?? "Unknown",
         (a, b) => a == "Unknown" || b == "Unknown"
            ? string.Compare(a, b, StringComparison.OrdinalIgnoreCase)
            : int.Parse(a).CompareTo(int.Parse(b)));

    public static (Func<IssueListRow, string> Key, Comparison<string> Order) Boolean(Func<IssueListRow, bool> get, string trueLabel, string falseLabel) =>
        (row => get(row) ? trueLabel : falseLabel,
         (a, b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase));

    public static (Func<IssueListRow, string> Key, Comparison<string> Order) TriState(
        Func<IssueListRow, bool?> get, string yesLabel, string noLabel, string unknownLabel)
    {
        int Rank(string label) => label == unknownLabel ? 0 : label == noLabel ? 1 : 2;
        return (row => get(row) switch { true => yesLabel, false => noLabel, null => unknownLabel },
                (a, b) => Rank(a).CompareTo(Rank(b)));
    }
}
