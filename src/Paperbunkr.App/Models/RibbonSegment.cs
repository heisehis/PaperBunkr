namespace Paperbunkr.App.Models;

public sealed class RibbonSegment
{
    public double Weight { get; init; } = 1;

    public double Fill { get; init; }

    public bool IsGhost { get; init; }

    public bool IsCurrent { get; init; }

    public string Label { get; init; } = string.Empty;

    public object? Tag { get; init; }

    public System.Collections.Generic.IReadOnlyList<BookNoteEntry> Flags { get; init; } = [];

    public bool CanOpen => !IsGhost && Tag is not null;
}
