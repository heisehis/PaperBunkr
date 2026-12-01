using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record FormatRule(string Format, Regex Pattern);

public static class FormatGuesser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    public static readonly IReadOnlyList<FormatRule> Rules =
    [
        new("Director's Cut", new Regex(@"\bdirector'?s[\s_\-]*cut\b", Options)),
        new("Trade Paper Back", new Regex(@"\b(?:tpb|trade[\s_\-]*paper[\s_\-]*back)\b", Options)),
        new("One Shot", new Regex(@"\bone[\s_\-]*shot\b", Options)),
        new("Black & White", new Regex(@"\b(?:black[\s_\-]*(?:and|&)[\s_\-]*white|b&w)(?![\p{L}\p{N}])", Options)),
        new("Annual", new Regex(@"\bannual\b", Options)),
    ];

    public static string? Guess(Issue issue)
    {
        if (!string.IsNullOrWhiteSpace(issue.EffectiveFormat()))
        {
            return null;
        }

        return Guess(issue.Series?.Name, issue.EffectiveTitle(), string.IsNullOrEmpty(issue.FilePath) ? null : Path.GetFileNameWithoutExtension(issue.FilePath));
    }

    public static string? Guess(params string?[] names)
    {
        foreach (FormatRule rule in Rules)
        {
            if (names.Any(n => !string.IsNullOrEmpty(n) && rule.Pattern.IsMatch(n)))
            {
                return rule.Format;
            }
        }

        return null;
    }
}
