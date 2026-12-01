using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.App.Models;

public sealed class ArcSearchResultRow
{
    public ArcSearchResultRow(ArcSearchResult result)
    {
        Result = result;
    }

    public ArcSearchResult Result { get; }

    public string Name => Result.Name;

    public string Summary
    {
        get
        {
            string publisher = string.IsNullOrEmpty(Result.Publisher) ? string.Empty : $" ({Result.Publisher})";
            return $"{publisher.Trim()} {Result.IssueCount} issue(s)".Trim();
        }
    }
}
