using System;

namespace Paperbunkr.App.Models;

public sealed record QuickOpenEntry(
    QuickOpenKind Kind,
    int? EntityId,
    string Primary,
    string? Secondary,
    string Icon,
    DateTime? RecencyUtc,
    string? Key = null)
{
    public string? CoverKey { get; init; }

    public bool Lead { get; init; }

    public string? Shortcut { get; init; }

    public bool HasShortcut => !string.IsNullOrEmpty(Shortcut);

    public bool HasNoShortcut => string.IsNullOrEmpty(Shortcut);

    public bool HasCover => CoverKey is not null;

    public bool HasNoCover => CoverKey is null;

    public string KindLabel => Kind switch
    {
        QuickOpenKind.Series => "series",
        QuickOpenKind.Book => "book",
        QuickOpenKind.Issue => "issue",
        QuickOpenKind.ReadingList => "reading list",
        QuickOpenKind.SmartList => "smart list",
        QuickOpenKind.Collection => "collection",
        QuickOpenKind.StoryEvent => "event",
        QuickOpenKind.Continuity => "continuity",
        QuickOpenKind.CastMember => Key?.ToLowerInvariant() ?? "cast",
        QuickOpenKind.Screen => "screen",
        QuickOpenKind.Action => "action",
        QuickOpenKind.PluginCommand => "plugin",
        _ => string.Empty,
    };
}

public enum QuickOpenKind
{
    Series,
    Book,
    Issue,
    ReadingList,
    SmartList,
    Collection,
    StoryEvent,
    Continuity,
    CastMember,
    Screen,
    Action,

    PluginCommand,
}
