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

    public string? SourceUrl => Result.SourceUrl;

    public bool HasSourceUrl => !string.IsNullOrWhiteSpace(SourceUrl);

    public string Summary
    {
        get
        {
            string? deck = string.IsNullOrWhiteSpace(Result.Deck) ? null : Result.Deck.Trim();
            string count = $"{Result.IssueCount} issue(s)";
            return string.IsNullOrWhiteSpace(deck) ? count : $"{deck} · {count}";
        }
    }
}
