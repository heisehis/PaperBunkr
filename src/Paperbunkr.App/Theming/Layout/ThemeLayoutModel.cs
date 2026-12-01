using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Paperbunkr.App.Theming.Layout;

public sealed record ThemeLayoutNode(string Id, string Type, IReadOnlyDictionary<string, JsonNode> Properties, IReadOnlyList<ThemeLayoutNode> Children)
{
    public string? Text(string name) => Properties.TryGetValue(name, out var node) && node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    public double? Number(string name) => Properties.TryGetValue(name, out var node) && node is JsonValue value && value.TryGetValue(out double number) ? number : null;

    public bool? Flag(string name) => Properties.TryGetValue(name, out var node) && node is JsonValue value && value.TryGetValue(out bool flag) ? flag : null;

    public JsonNode? Raw(string name) => Properties.TryGetValue(name, out var node) ? node : null;

    public IEnumerable<ThemeLayoutNode> SelfAndDescendants()
    {
        yield return this;
        foreach (var child in Children)
        {
            foreach (var node in child.SelfAndDescendants())
            {
                yield return node;
            }
        }
    }
}

public sealed record ThemeLayoutBreakpoint(string Name, double? MinWidth, double? MaxWidth, IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonNode>> Overrides)
{
    public bool Matches(double width) => (MinWidth is null || width >= MinWidth) && (MaxWidth is null || width <= MaxWidth);
}

public sealed record ThemeLayoutDocument(string Screen, ThemeLayoutNode Root, IReadOnlyList<ThemeLayoutBreakpoint> Breakpoints)
{
    public ThemeLayoutBreakpoint? BreakpointFor(double width) => Breakpoints.FirstOrDefault(b => b.Matches(width));

    public ThemeLayoutNode RootFor(ThemeLayoutBreakpoint? breakpoint) => breakpoint is null ? Root : Apply(Root, breakpoint.Overrides);

    private static ThemeLayoutNode Apply(ThemeLayoutNode node, IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonNode>> overrides)
    {
        var properties = node.Properties;
        if (overrides.TryGetValue(node.Id, out var patch))
        {
            var merged = new Dictionary<string, JsonNode>(node.Properties, StringComparer.Ordinal);
            foreach (var (name, value) in patch)
            {
                merged[name] = value;
            }

            properties = merged;
        }

        return node with { Properties = properties, Children = node.Children.Select(child => Apply(child, overrides)).ToList() };
    }
}

public sealed record ThemeLayoutSlot(string Type, string Description, bool Unique = true, string? KeyProperty = null, IReadOnlyList<string>? AllowedKeys = null);

public sealed class ThemeLayoutContract
{
    public required string Screen { get; init; }

    public int Version { get; init; } = 1;

    public required IReadOnlyList<ThemeLayoutSlot> Slots { get; init; }

    public IReadOnlyDictionary<string, string> Bindings { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Commands { get; init; } = new Dictionary<string, string>();

    public IReadOnlyList<IReadOnlyList<string>> RequiredAnyOf { get; init; } = Array.Empty<IReadOnlyList<string>>();

    public ThemeLayoutSlot? FindSlot(string type) => Slots.FirstOrDefault(s => string.Equals(s.Type, type, StringComparison.Ordinal));
}

public enum ThemeLayoutPropertyKind
{
    Number,
    Text,
    Flag,

    Thickness,

    Condition,

    Paint,

    Template,
}

public static class ThemeLayoutVocabulary
{
    public const int MaxDepth = 12;
    public const int MaxNodes = 200;
    public const int MaxChildren = 40;
    public const int MaxBreakpoints = 6;

    public static readonly IReadOnlyDictionary<string, (int Min, int Max)> BuiltInTypes = new Dictionary<string, (int, int)>(StringComparer.Ordinal)
    {
        ["Stack"] = (0, MaxChildren),
        ["Grid"] = (0, MaxChildren),
        ["Dock"] = (0, MaxChildren),
        ["Split"] = (2, 2),
        ["Tabs"] = (1, 12),
        ["Overlay"] = (1, MaxChildren),
        ["Scroll"] = (1, 1),
        ["Panel"] = (0, 1),
        ["Text"] = (0, 0),
        ["Image"] = (0, 0),
        ["Icon"] = (0, 0),
        ["Button"] = (0, 0),
        ["Spacer"] = (0, 0),
        ["Divider"] = (0, 0),

        ["Extension"] = (0, 1),
    };

    private static readonly Dictionary<string, ThemeLayoutPropertyKind> Common = new(StringComparer.Ordinal)
    {
        ["width"] = ThemeLayoutPropertyKind.Number,
        ["height"] = ThemeLayoutPropertyKind.Number,
        ["minWidth"] = ThemeLayoutPropertyKind.Number,
        ["maxWidth"] = ThemeLayoutPropertyKind.Number,
        ["minHeight"] = ThemeLayoutPropertyKind.Number,
        ["maxHeight"] = ThemeLayoutPropertyKind.Number,
        ["margin"] = ThemeLayoutPropertyKind.Thickness,
        ["align"] = ThemeLayoutPropertyKind.Text,
        ["valign"] = ThemeLayoutPropertyKind.Text,
        ["visible"] = ThemeLayoutPropertyKind.Condition,
        ["opacity"] = ThemeLayoutPropertyKind.Number,
        ["motion"] = ThemeLayoutPropertyKind.Text,

        ["dock"] = ThemeLayoutPropertyKind.Text,
        ["column"] = ThemeLayoutPropertyKind.Number,
        ["row"] = ThemeLayoutPropertyKind.Number,
        ["columnSpan"] = ThemeLayoutPropertyKind.Number,
        ["rowSpan"] = ThemeLayoutPropertyKind.Number,
        ["title"] = ThemeLayoutPropertyKind.Template,
    };

    private static readonly Dictionary<string, Dictionary<string, ThemeLayoutPropertyKind>> PerType = new(StringComparer.Ordinal)
    {
        ["Stack"] = new() { ["orientation"] = ThemeLayoutPropertyKind.Text, ["spacing"] = ThemeLayoutPropertyKind.Number, ["padding"] = ThemeLayoutPropertyKind.Thickness },
        ["Grid"] = new() { ["columns"] = ThemeLayoutPropertyKind.Text, ["rows"] = ThemeLayoutPropertyKind.Text, ["columnSpacing"] = ThemeLayoutPropertyKind.Number, ["rowSpacing"] = ThemeLayoutPropertyKind.Number, ["padding"] = ThemeLayoutPropertyKind.Thickness },
        ["Dock"] = new() { ["lastChildFill"] = ThemeLayoutPropertyKind.Flag, ["padding"] = ThemeLayoutPropertyKind.Thickness },
        ["Split"] = new() { ["orientation"] = ThemeLayoutPropertyKind.Text, ["ratio"] = ThemeLayoutPropertyKind.Number, ["resizable"] = ThemeLayoutPropertyKind.Flag },
        ["Tabs"] = new(),
        ["Overlay"] = new(),
        ["Scroll"] = new() { ["padding"] = ThemeLayoutPropertyKind.Thickness },
        ["Panel"] = new() { ["background"] = ThemeLayoutPropertyKind.Paint, ["border"] = ThemeLayoutPropertyKind.Paint, ["borderWidth"] = ThemeLayoutPropertyKind.Number, ["radius"] = ThemeLayoutPropertyKind.Number, ["padding"] = ThemeLayoutPropertyKind.Thickness },
        ["Text"] = new() { ["text"] = ThemeLayoutPropertyKind.Template, ["style"] = ThemeLayoutPropertyKind.Text, ["color"] = ThemeLayoutPropertyKind.Paint, ["wrap"] = ThemeLayoutPropertyKind.Flag },
        ["Image"] = new() { ["source"] = ThemeLayoutPropertyKind.Text, ["stretch"] = ThemeLayoutPropertyKind.Text },
        ["Icon"] = new() { ["name"] = ThemeLayoutPropertyKind.Text, ["size"] = ThemeLayoutPropertyKind.Number },
        ["Button"] = new() { ["text"] = ThemeLayoutPropertyKind.Template, ["command"] = ThemeLayoutPropertyKind.Text, ["icon"] = ThemeLayoutPropertyKind.Text, ["style"] = ThemeLayoutPropertyKind.Text },
        ["Spacer"] = new() { ["size"] = ThemeLayoutPropertyKind.Number },
        ["Divider"] = new() { ["orientation"] = ThemeLayoutPropertyKind.Text },
        ["Extension"] = new() { ["provider"] = ThemeLayoutPropertyKind.Text, ["component"] = ThemeLayoutPropertyKind.Text },
    };

    public static readonly IReadOnlyDictionary<string, string[]> Words = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["align"] = new[] { "left", "center", "right", "stretch" },
        ["valign"] = new[] { "top", "center", "bottom", "stretch" },
        ["dock"] = new[] { "left", "top", "right", "bottom", "fill" },
        ["orientation"] = new[] { "vertical", "horizontal" },
        ["stretch"] = new[] { "fill", "uniform", "uniformToFill", "none" },
    };

    public static readonly IReadOnlyList<string> TextStyles = new[] { "hero", "heading", "body", "caption" };

    public static readonly IReadOnlyList<string> ButtonStyles = new[] { "primary", "secondary", "ghost" };

    public static bool IsBuiltIn(string type) => BuiltInTypes.ContainsKey(type);

    public static ThemeLayoutPropertyKind? PropertyKind(string type, string property, ThemeLayoutSlot? slot)
    {
        if (Common.TryGetValue(property, out var common))
        {
            return common;
        }

        if (PerType.TryGetValue(type, out var own) && own.TryGetValue(property, out var kind))
        {
            return kind;
        }

        return slot?.KeyProperty is { } key && key == property ? ThemeLayoutPropertyKind.Text : null;
    }

    public static bool TryParseThickness(JsonNode node, out (double Left, double Top, double Right, double Bottom) thickness)
    {
        thickness = default;
        if (node is JsonValue value && value.TryGetValue(out double uniform))
        {
            if (uniform is < 0 or > 400)
            {
                return false;
            }

            thickness = (uniform, uniform, uniform, uniform);
            return true;
        }

        if (node is not JsonValue textValue || !textValue.TryGetValue(out string? text) || string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = new List<double>();
        foreach (string part in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || number is < 0 or > 400)
            {
                return false;
            }

            parts.Add(number);
        }

        switch (parts.Count)
        {
            case 1: thickness = (parts[0], parts[0], parts[0], parts[0]); return true;
            case 2: thickness = (parts[0], parts[1], parts[0], parts[1]); return true;
            case 4: thickness = (parts[0], parts[1], parts[2], parts[3]); return true;
            default: return false;
        }
    }

    public static IEnumerable<string> Placeholders(string template)
    {
        int index = 0;
        while (index < template.Length)
        {
            int open = template.IndexOf('{', index);
            if (open < 0)
            {
                yield break;
            }

            int close = template.IndexOf('}', open + 1);
            if (close < 0)
            {
                yield break;
            }

            string name = template[(open + 1)..close].Trim();
            if (name.Length > 0)
            {
                yield return name;
            }

            index = close + 1;
        }
    }
}
