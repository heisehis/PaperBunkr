using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Models;

public sealed class ReaderThumbnailSample
{
    public bool IsSelected { get; init; }
    public required IBrush CoverBrush { get; init; }

    public int PageNumber { get; init; }

    public string PageNumberText => PageNumber > 0 ? $"Page {PageNumber}" : string.Empty;

    public Bitmap? CoverImage { get; init; }

    public bool IsBookmarked { get; init; }

    public string AccessiblePageLabel => IsBookmarked ? $"{PageNumberText}, bookmarked" : PageNumberText;

    public bool HasNote { get; init; }

    public Paperbunkr.Data.Entities.PageType PageType { get; init; }

    public bool HasPageTypeBadge => PageType != Paperbunkr.Data.Entities.PageType.Story;

    public string PageTypeBadgeText => PageType switch
    {
        Paperbunkr.Data.Entities.PageType.Cover => "C",
        Paperbunkr.Data.Entities.PageType.Advertisement => "A",
        Paperbunkr.Data.Entities.PageType.Deleted => "D",
        _ => string.Empty,
    };

    public bool IsRotated { get; init; }

    public Paperbunkr.Data.Entities.PageSpreadPosition SpreadHint { get; init; }

    public bool HasSpreadHint => SpreadHint != Paperbunkr.Data.Entities.PageSpreadPosition.Default;

    public bool IsNearHint => SpreadHint == Paperbunkr.Data.Entities.PageSpreadPosition.Near;

    public bool IsFarHint => SpreadHint == Paperbunkr.Data.Entities.PageSpreadPosition.Far;
}
