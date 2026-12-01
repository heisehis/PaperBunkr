using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Models;

public sealed class PosterRailItem
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public string? SubLabel { get; init; }

    public IBrush? CoverBrush { get; init; }

    public Bitmap? CoverImage { get; init; }

    public string? CoverKey { get; init; }

    public bool IsRead { get; init; }

    public bool IsSuggestion { get; init; }

    public object? Payload { get; init; }
}
