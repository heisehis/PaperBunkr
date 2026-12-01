using Avalonia.Media;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed class HomeUpNextRow
{
    public required UpNextItem Item { get; init; }

    public required int Rank { get; init; }

    public required IBrush CoverBrush { get; init; }

    public IImage? CoverImage { get; init; }

    public string? TimeLeft { get; init; }

    public bool HasTimeLeft => !string.IsNullOrEmpty(TimeLeft);

    public int IssueId => Item.IssueId;

    public string Title => $"{Item.SeriesName} {Item.IssueLabel}";

    public string Reason => Item.ReasonText;

    public string AccessibleName => HasTimeLeft ? $"{Rank}. {Title}. {Reason}. {TimeLeft}" : $"{Rank}. {Title}. {Reason}";
}
