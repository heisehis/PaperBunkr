using System.Text;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ReadingLists;

public static class ReadingListTextExporter
{
    public static string Export(PaperbunkrDbContext context, int readingListId)
    {
        var list = context.ReadingLists
            .Include(r => r.Items).ThenInclude(i => i.Issue).ThenInclude(i => i!.Series)
            .Include(r => r.Items).ThenInclude(i => i.Issue).ThenInclude(i => i!.MetadataProposals)
            .First(r => r.Id == readingListId);

        var items = list.Items.OrderBy(i => i.SortOrder).ToList();

        var sb = new StringBuilder();
        sb.AppendLine($"# {list.Name}");
        sb.AppendLine();
        sb.AppendLine($"{items.Count} issue{(items.Count == 1 ? string.Empty : "s")}");
        sb.AppendLine();

        for (int i = 0; i < items.Count; i++)
        {
            var issue = items[i].Issue!;
            string series = issue.Series?.Name ?? "Unknown Series";
            string year = issue.EffectiveYear() is int y ? $" ({y})" : string.Empty;
            string note = string.IsNullOrWhiteSpace(items[i].Notes)
                ? string.Empty
                : " — " + items[i].Notes!.Replace("\r\n", " ").Replace('\n', ' ').Trim();
            sb.AppendLine($"{i + 1}. {series} #{issue.EffectiveNumber()}{year}{note}");
        }

        return sb.ToString();
    }
}
