using System;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed class AniListMatchSample
{
    public required string ExternalId { get; init; }
    public required string Title { get; init; }
    public string? Url { get; init; }
    public required double Confidence { get; init; }
    public required MatchTier Tier { get; init; }

    public int ConfidencePercent => (int)Math.Round(Confidence * 100);

    public string TierLabel => Tier switch
    {
        MatchTier.Auto => "Best match",
        MatchTier.NeedsReview => "Possible match",
        _ => "Low confidence",
    };

    public string TierClass => Tier switch
    {
        MatchTier.Auto => "auto",
        MatchTier.NeedsReview => "review",
        _ => "reject",
    };
}
