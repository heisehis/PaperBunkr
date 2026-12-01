using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;

namespace Paperbunkr.App.Models;

public sealed record CollectionBadge(Color? Accent, string Name);

public interface ITileCollectionSource
{
    IReadOnlyList<CollectionBadge> CollectionBadges { get; }

    string? CollectionBadgeTooltip { get; }
}

public static class CollectionBadgeText
{
    public static string? Tooltip(IReadOnlyList<CollectionBadge> badges) =>
        badges.Count == 0 ? null : "In: " + string.Join(", ", badges.Select(b => b.Name));
}
