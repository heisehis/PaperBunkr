using FluentIcons.Common;

namespace Paperbunkr.App.Models;

public sealed record SeriesStatusStyle(string Label, Symbol Icon, string ForegroundKey, string BackgroundKey)
{
    public static SeriesStatusStyle? For(string? status) => status switch
    {
        "Ongoing" => new("Ongoing", Symbol.PlayCircle, "PbSuccessBrush", "PbSuccessSoftBrush"),
        "Completed" => new("Completed", Symbol.CheckmarkCircle, "PbAccentTextBrush", "PbAccentSoftBrush"),
        "Hiatus" => new("Hiatus", Symbol.PauseCircle, "PbBadgeBrush", "PbBadgeSoftBrush"),
        "Cancelled" => new("Cancelled", Symbol.DismissCircle, "PbDangerBrush", "PbDangerSoftBrush"),
        _ => null,
    };
}
