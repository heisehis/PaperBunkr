using System.Collections.Generic;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FluentIcons.Common;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Collections;

namespace Paperbunkr.App.Models;

public sealed class CollectionBannerState
{
    public required int CollectionId { get; init; }

    public required string Name { get; init; }

    public string? IconGlyph { get; init; }

    public bool HasGlyph => CollectionIconResolver.Resolve(IconGlyph) is not null;

    public string? AccentColor { get; init; }

    public bool IsPinned { get; init; }

    public bool IsSmart { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<MdBlock> DescriptionBlocks => MarkdownLite.ParseDescription(Description);

    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);

    public IReadOnlyList<string> StatChips { get; init; } = new List<string>();

    public string? ReadText { get; init; }

    public double? ReadFraction { get; init; }

    public LibraryTile? CoverTile { get; init; }

    public Bitmap? ManualCover { get; init; }

    public IBrush CoverBrush { get; init; } = Brushes.Gray;

    public string AutomationName => $"Collection {Name}";

    public static IReadOnlyList<string> BuildStats(IEnumerable<CollectionMember> members)
    {
        int series = 0, issues = 0, books = 0;
        foreach (var member in members)
        {
            switch (member.Kind)
            {
                case CollectionMemberKind.Series: series++; break;
                case CollectionMemberKind.Issue: issues++; break;
                case CollectionMemberKind.Book: books++; break;
            }
        }

        var chips = new List<string>();
        if (series > 0) chips.Add(series == 1 ? "1 series" : $"{series} series");
        if (issues > 0) chips.Add(issues == 1 ? "1 issue" : $"{issues} issues");
        if (books > 0) chips.Add(books == 1 ? "1 book" : $"{books} books");
        return chips;
    }
}
