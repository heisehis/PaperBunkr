using System.Globalization;
using System.Text;

namespace Paperbunkr.Data.Acquisition;

public static class PullSheetFormatter
{
    public const string UnknownPublisher = "Other publishers";

    public static string Format(IReadOnlyList<DigestRelease> items, DateTime today)
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        var sb = new StringBuilder();
        sb.Append("Pull sheet - ").Append(today.ToString("MMM d, yyyy", culture)).Append('\n');
        if (items.Count == 0)
        {
            sb.Append('\n').Append("Nothing to order.").Append('\n');
            return sb.ToString();
        }

        var groups = items
            .GroupBy(d => string.IsNullOrWhiteSpace(d.Series?.Publisher) ? UnknownPublisher : d.Series!.Publisher!.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key == UnknownPublisher ? 1 : 0)
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            sb.Append('\n').Append(group.Key).Append('\n');
            foreach (var d in group.OrderBy(d => d.Release.SeriesName, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.Release.IssueNumber, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(d.Release.SeriesName).Append(" #").Append(d.Release.IssueNumber);
                if (d.Release.FocDate is DateTime foc)
                {
                    sb.Append(" - order by ").Append(foc.ToString("ddd MMM d", culture));
                }

                sb.Append('\n');
            }
        }

        return sb.ToString();
    }
}
