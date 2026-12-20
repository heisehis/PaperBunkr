using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public enum PathSpineState
{
    Before,
    Current,
    After,
}

public abstract partial class PathItem : ObservableObject
{
    public PathSpineState Spine { get; init; }

    public bool SpineLit => Spine == PathSpineState.Before;
}

public sealed partial class ChapterHeaderItem : PathItem
{
    public string Label { get; init; } = string.Empty;

    public int Count { get; init; }

    public int ReadCount { get; init; }

    public bool IsCurrent { get; init; }

    public IReadOnlyList<int> ItemIds { get; init; } = Array.Empty<int>();

    public bool IsComplete => Count > 0 && ReadCount >= Count;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption))]
    [NotifyPropertyChangedFor(nameof(Chevron))]
    private bool _isCollapsed;

    public string Caption => $"{(IsCollapsed ? "▸" : "▾")} {Label} · {Count} · {(IsComplete ? "all read" : $"{ReadCount} read")}";

    public string CaptionText => $"{Label}";

    public FluentIcons.Common.Symbol Chevron => IsCollapsed ? FluentIcons.Common.Symbol.ChevronRight : FluentIcons.Common.Symbol.ChevronDown;

    public string CountText => IsComplete ? "all read" : $"{ReadCount} of {Count} read";

    public double ReadFraction => Count == 0 ? 0 : (double)ReadCount / Count;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renameText = string.Empty;
}

public abstract partial class PathIssueItem : PathItem
{
    [ObservableProperty]
    private bool _isPeeked;

    public required ReadingListItemRowViewModel Row { get; init; }

    public bool DotRead => Row.IsRead;

    public bool DotMissing => Row.IsMissing;

    public bool HasNote => !string.IsNullOrWhiteSpace(Row.Notes);

    public string YearText => Row.Item.Issue?.EffectiveYear() is int y && y > 0 ? y.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
}

public sealed partial class PathRowItem : PathIssueItem
{
}

public sealed partial class PathEditRowItem : PathIssueItem
{
}

public sealed partial class UpNextItem : PathItem
{
    [ObservableProperty]
    private bool _isPeeked;

    public required ReadingListItemRowViewModel Row { get; init; }

    public string Caption { get; init; } = string.Empty;

    public string? Summary => Row.Item.Issue?.Summary;

    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);

    public bool HasNote => !string.IsNullOrWhiteSpace(Row.Notes);
}

public sealed class EmptyListItem : PathItem
{
}

public sealed class CoverTileItem
{
    public required ReadingListItemRowViewModel Row { get; init; }

    public string? ChapterCaption { get; init; }

    public string Caption { get; init; } = string.Empty;

    public bool IsNextUp => Row.IsNextUp;

    public string Badge => Row.IsMissing ? "MISSING" : Row.IsRead ? "READ" : string.Empty;

    public bool HasBadge => Badge.Length > 0;

    public string LongCaption => $"{Row.Position} · {Row.TitleLine}";

    public double CoverOpacity => Row.IsRead ? 0.45 : 1;
}

public static class ReadingPathBuilder
{
    public static IReadOnlyList<PathItem> Build(IReadOnlyList<ReadingListItemRowViewModel> rows, IReadOnlySet<string> collapsed, bool editing)
    {
        if (rows.Count == 0)
        {
            return new PathItem[] { new EmptyListItem() };
        }

        int nextIndex = Enumerable.Range(0, rows.Count).FirstOrDefault(i => rows[i].IsNextUp, -1);
        var items = new List<PathItem>();
        int index = 0;
        foreach (var (label, run) in ReadingListGrouping.Runs(rows, r => r.Item.GroupLabel))
        {
            int start = index;
            int end = index + run.Count - 1;
            index += run.Count;
            bool holdsNext = nextIndex >= start && nextIndex <= end;
            bool isCollapsed = !editing && label.Length > 0 && !holdsNext && collapsed.Contains(label);

            if (label.Length > 0)
            {
                items.Add(new ChapterHeaderItem
                {
                    Label = label,
                    Count = run.Count,
                    ReadCount = run.Count(r => r.IsRead),
                    IsCurrent = holdsNext,
                    ItemIds = run.Select(r => r.Item.Id).ToList(),
                    IsCollapsed = isCollapsed,
                    Spine = SpineFor(start, nextIndex),
                });
            }

            if (isCollapsed)
            {
                continue;
            }

            for (int k = 0; k < run.Count; k++)
            {
                int position = start + k;
                var row = run[k];
                if (!editing && position == nextIndex)
                {
                    items.Add(new UpNextItem { Row = row, Caption = $"Up next · {position + 1} of {rows.Count}", Spine = PathSpineState.Current });
                }
                else if (editing)
                {
                    items.Add(new PathEditRowItem { Row = row, Spine = SpineFor(position, nextIndex) });
                }
                else
                {
                    items.Add(new PathRowItem { Row = row, Spine = SpineFor(position, nextIndex) });
                }
            }
        }

        return items;
    }

    private static PathSpineState SpineFor(int position, int nextIndex) =>
        nextIndex < 0 ? PathSpineState.Before
        : position < nextIndex ? PathSpineState.Before
        : position == nextIndex ? PathSpineState.Current
        : PathSpineState.After;

    public static HashSet<string> DefaultCollapsed(IReadOnlyList<ReadingListItemRowViewModel> rows) =>
        ReadingListGrouping.Runs(rows, r => r.Item.GroupLabel)
            .Where(run => run.Label.Length > 0 && run.Items.All(r => r.IsRead))
            .Select(run => run.Label)
            .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyList<CoverTileItem> BuildCovers(IReadOnlyList<ReadingListItemRowViewModel> rows)
    {
        var tiles = new List<CoverTileItem>();
        foreach (var (label, run) in ReadingListGrouping.Runs(rows, r => r.Item.GroupLabel))
        {
            for (int k = 0; k < run.Count; k++)
            {
                var row = run[k];
                string state = row.IsNextUp ? "▶ next" : row.IsRead ? "✓" : row.IsMissing ? "missing" : string.Empty;
                tiles.Add(new CoverTileItem
                {
                    Row = row,
                    ChapterCaption = k == 0 && label.Length > 0 ? label : null,
                    Caption = $"{row.Position} {state}".TrimEnd(),
                });
            }
        }

        return tiles;
    }
}
