using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ReadingHistoryLabels
{
    public static string? IssueLabel(Issue issue)
    {
        if (NonBlank(issue.EffectiveNumber()) is string number)
        {
            return $"#{number}";
        }

        if (NonBlank(issue.EffectiveVolume()) is string volume)
        {
            return $"Vol. {volume}";
        }

        return NonBlank(issue.EffectiveTitle());
    }

    public static string BookGroupTitle(Book book, BookSeries? series) =>
        series is not null && NonBlank(series.Name) is string name ? name : book.Title;

    public static string? BookLabel(Book book, BookSeries? series) => series is null ? null : NonBlank(book.Title);

    private static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
