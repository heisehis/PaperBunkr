namespace Paperbunkr.App.Models;

public sealed class HomeContinueReadingCard
{
    public required SeriesCardSample Series { get; init; }
    public int ResumeIssueId { get; init; }

    public double ResumeProgressFraction { get; init; }

    public required string ResumeIssueBadge { get; init; }

    public string? TimeLeft { get; init; }
}
