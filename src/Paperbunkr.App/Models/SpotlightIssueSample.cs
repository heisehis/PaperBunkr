using System.Collections.Generic;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed class SpotlightIssueSample
{
    public int IssueId { get; init; }
    public int SeriesId { get; init; }
    public required string SeriesName { get; init; }
    public required string Title { get; init; }
    public required IBrush CoverBrush { get; init; }
    public Bitmap? CoverImage { get; init; }

    public required string Meta { get; init; }

    public required string Synopsis { get; init; }

    public string NumberLabel { get; init; } = string.Empty;

    public string DisplayTitle { get; init; } = string.Empty;

    public static SpotlightIssueSample FromIssue(Issue issue, bool isNew = false)
    {
        string seriesName = issue.Series?.Name ?? string.Empty;
        var coverImage = CoverImageCache.Get(issue.Id, issue.FilePath, issue.FileSize);

        string numberSegment = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}";
        string synopsis = !string.IsNullOrWhiteSpace(issue.Summary)
            ? issue.Summary!.Trim()
            : $"{(string.IsNullOrWhiteSpace(seriesName) ? "This issue" : seriesName)} {numberSegment} — pulled from your unread shelf. Start reading.";
        var metaSegments = new List<string> { numberSegment };
        if (issue.PageCount is > 0)
        {
            metaSegments.Add($"{issue.PageCount} pages");
        }
        if (isNew)
        {
            metaSegments.Add("New");
        }

        return new SpotlightIssueSample
        {
            IssueId = issue.Id,
            SeriesId = issue.SeriesId,
            SeriesName = seriesName,
            Title = issue.EffectiveTitle() ?? numberSegment,
            CoverBrush = SeriesCardSample.CoverBrushFor(seriesName),
            CoverImage = coverImage,
            NumberLabel = numberSegment,
            DisplayTitle = issue.EffectiveTitle() is { Length: > 0 } t && t != numberSegment ? $"{numberSegment} · {t}" : numberSegment,
            Meta = string.Join(" · ", metaSegments),
            Synopsis = synopsis,
        };
    }
}
