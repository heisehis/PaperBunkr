using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Models;

public class FileAssociationSummary
{
    public string Name { get; init; } = string.Empty;

    public string ExtensionList { get; init; } = string.Empty;

    public IReadOnlyList<string> Extensions { get; init; } = Array.Empty<string>();

    public bool IsAssociated { get; init; }

    public IReadOnlyList<string> ThumbnailExtensions { get; init; } = Array.Empty<string>();

    public bool HasThumbnail => ThumbnailExtensions.Count > 0;

    public bool IsThumbnailEnabled { get; init; }

    public string? ThumbnailOwner { get; init; }

    public bool HasThumbnailOwner => ThumbnailOwner is not null;

    public string ThumbnailOwnerLabel => "Thumbnail: " + ThumbnailOwner;
}
