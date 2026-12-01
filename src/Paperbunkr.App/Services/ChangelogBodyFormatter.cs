using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Services;

public enum ChangelogTagKind
{
    Added,
    Changed,
    Fixed,
    Removed,
    Security,
    Other,
}

public sealed record ChangelogBodyGroup(string? Category, ChangelogTagKind Kind, IReadOnlyList<MdBlock> Blocks)
{
    public bool IsRemovalOrSecurity => Kind is ChangelogTagKind.Removed or ChangelogTagKind.Security;
}

public static class ChangelogBodyFormatter
{
    private static readonly Regex CategoryHeadingPattern = new(@"^###\s*(?<category>.+?)\s*$", RegexOptions.Multiline);

    public static IReadOnlyList<ChangelogBodyGroup> Format(string body)
    {
        var groups = new List<ChangelogBodyGroup>();
        var matches = CategoryHeadingPattern.Matches(body);

        string preamble = (matches.Count == 0 ? body : body[..matches[0].Index]).Trim();
        if (preamble.Length > 0)
        {
            groups.Add(new ChangelogBodyGroup(null, ChangelogTagKind.Other, MarkdownLite.Parse(preamble)));
        }

        for (int i = 0; i < matches.Count; i++)
        {
            var match = matches[i];
            string category = match.Groups["category"].Value;
            int contentStart = match.Index + match.Length;
            int contentEnd = i + 1 < matches.Count ? matches[i + 1].Index : body.Length;
            var blocks = MarkdownLite.Parse(body[contentStart..contentEnd]);
            if (blocks.Count > 0)
            {
                groups.Add(new ChangelogBodyGroup(category, KindOf(category), blocks));
            }
        }

        return groups;
    }

    public static ChangelogTagKind KindOf(string category) => category.Trim().ToLowerInvariant() switch
    {
        "added" => ChangelogTagKind.Added,
        "changed" => ChangelogTagKind.Changed,
        "fixed" => ChangelogTagKind.Fixed,
        "removed" => ChangelogTagKind.Removed,
        "security" => ChangelogTagKind.Security,
        _ => ChangelogTagKind.Other,
    };
}
