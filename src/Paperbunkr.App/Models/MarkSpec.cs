using FluentIcons.Common;

namespace Paperbunkr.App.Models;

public enum MarkKind
{
    None,

    Text,

    LetterMark,

    Glyph,

    SvgAsset,

    Flag,

    Raster,
}

public sealed record MarkSpec(
    MarkKind Kind,
    string? AssetPath = null,
    Symbol? Glyph = null,
    string? Text = null,
    string? Background = null,
    string? Foreground = null)
{
    public static readonly MarkSpec None = new(MarkKind.None);

    public static MarkSpec PlainText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? None : new MarkSpec(MarkKind.Text, Text: value);

    public bool HasMark => Kind is not (MarkKind.None or MarkKind.Text);
}
