using System;
using System.Collections.Generic;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public enum FormatSignalStrength
{
    None,
    Weak,
    Strong,
}

public sealed record FormatSignalInfo(FormatSignalStrength Strength, EventMembershipRole? SuggestedRole);

public static class FormatSignalCatalog
{
    public static readonly IReadOnlyList<string> CeDefaultFormats = new[]
    {
        "1/2", "Annual", "Black & White", "Director's Cut", "Epilogue", "Giant", "King", "Minus 1",
        "Sketch", "Special", "Preview", "Prologue", "Trade Paper Back", "One Shot", "Web Comic", "Hardcover",
    };

    public static readonly IReadOnlyDictionary<string, FormatSignalInfo> Defaults = new Dictionary<string, FormatSignalInfo>(StringComparer.OrdinalIgnoreCase)
    {
        ["Prologue"] = new(FormatSignalStrength.Strong, EventMembershipRole.Prologue),
        ["Epilogue"] = new(FormatSignalStrength.Strong, EventMembershipRole.Epilogue),
        ["Annual"] = new(FormatSignalStrength.Strong, null),
        ["Special"] = new(FormatSignalStrength.Strong, null),
        ["One Shot"] = new(FormatSignalStrength.Strong, null),
        ["Minus 1"] = new(FormatSignalStrength.Weak, EventMembershipRole.Prologue),
        ["Giant"] = new(FormatSignalStrength.Weak, null),
        ["King"] = new(FormatSignalStrength.Weak, null),
        ["1/2"] = new(FormatSignalStrength.Weak, null),
        ["Preview"] = new(FormatSignalStrength.Weak, null),
    };

    private static readonly FormatSignalInfo NoSignal = new(FormatSignalStrength.None, null);

    public static FormatSignalInfo Resolve(string? format) =>
        string.IsNullOrWhiteSpace(format) ? NoSignal : Defaults.GetValueOrDefault(format, NoSignal);
}
