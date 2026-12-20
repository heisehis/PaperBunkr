using System.Linq;
using Paperbunkr.App.Services.Books;

namespace Paperbunkr.App.Models;

public sealed record BookSpreadModel(BookCardSample Card, BookSpreadMode Mode, string? Quote, string MetaLine)
{
    public bool IsNowReading => Mode == BookSpreadMode.NowReading;

    public string Overline => IsNowReading ? "NOW READING" : "UP NEXT";

    public string ActionLabel => IsNowReading ? "Continue reading" : "Start reading";

    public bool HasQuote => !string.IsNullOrWhiteSpace(Quote);

    public string PageText => HasQuote ? $"…{Quote}" : Card.Title;

    public bool HasMetaLine => !string.IsNullOrWhiteSpace(MetaLine);

    public string Byline
    {
        get
        {
            string? series = Card.HasSeries
                ? Card.SeriesIndex is float index ? $"{Card.SeriesName} #{index:0.##}" : Card.SeriesName
                : null;
            return string.Join(" · ", new[] { Card.Author, series }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }
    }
}
