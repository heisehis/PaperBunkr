using System.Collections.Generic;
using Avalonia;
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

    public Bitmap? BackdropImage { get; init; }

    public static SpotlightIssueSample FromIssue(Issue issue)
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
        metaSegments.Add("New");

        return new SpotlightIssueSample
        {
            IssueId = issue.Id,
            SeriesId = issue.SeriesId,
            SeriesName = seriesName,
            Title = issue.EffectiveTitle() ?? numberSegment,
            CoverBrush = SeriesCardSample.CoverBrushFor(seriesName),
            CoverImage = coverImage,
            BackdropImage = coverImage is not null ? BackdropBlurRenderer.Render(coverImage, new PixelSize(1600, 360)) : null,
            Meta = string.Join(" · ", metaSegments),
            Synopsis = synopsis,
        };
    }
}
