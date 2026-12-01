using FluentIcons.Common;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public readonly record struct ReadingStatusPresentation(Symbol Glyph, string Label, string? Hex)
{
    public bool HasGlyph => Label.Length > 0;

    public static ReadingStatusPresentation For(ReadingStatus status) => status switch
    {
        ReadingStatus.Reading   => new(Symbol.BookOpen,        "Reading",    "#E0995A"),
        ReadingStatus.ReReading => new(Symbol.ArrowSync,       "Re-reading", "#E0995A"),
        ReadingStatus.Completed => new(Symbol.CheckmarkCircle, "Completed",  "#5FA889"),
        ReadingStatus.Paused    => new(Symbol.PauseCircle,     "On Hold",    "#D7AC4C"),
        ReadingStatus.Dropped   => new(Symbol.DismissCircle,   "Dropped",    "#D96C6C"),
        ReadingStatus.Planned   => new(Symbol.Clock,           "Planned",    "#77726A"),
        _ => new(Symbol.Circle, string.Empty, null),
    };
}
