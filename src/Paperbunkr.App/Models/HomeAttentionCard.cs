using Avalonia.Media;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed class HomeAttentionCard
{
    public required HomeAttention Attention { get; init; }

    public required IBrush CoverBrush { get; init; }

    public IImage? CoverImage { get; init; }

    public string Headline => Attention.Headline;

    public string Reason => Attention.Reason;

    public string ActionLabel => Attention.ActionLabel;
}
