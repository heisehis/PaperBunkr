using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Models;

public sealed class TimelineIssueCard
{
    public required int IssueId { get; init; }
    public required string Title { get; init; }
    public required string SeriesName { get; init; }
    public required bool IsUnread { get; init; }
    public required bool IsReducedConfidence { get; init; }
    public string? ConfidenceReason { get; init; }
    public required IBrush CoverBrush { get; init; }
    public Bitmap? CoverImage { get; init; }
    public string? YearLabel { get; init; }

    public int? Year { get; init; }
}
