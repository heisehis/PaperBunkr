using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Services;

public sealed record ChangelogEntry(string Version, string? Date, string Body);

public static class ChangelogParser
{
    private static readonly Regex HeadingPattern =
        new(@"^##\s*\[(?<version>[^\]]+)\](?:\s*-\s*(?<date>\S+))?\s*$", RegexOptions.Multiline);

    public static IReadOnlyList<ChangelogEntry> LoadBundledEntries()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "CHANGELOG.md");
        return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    public static IReadOnlyList<ChangelogEntry> Parse(string markdown)
    {
        var entries = new List<ChangelogEntry>();
        var matches = HeadingPattern.Matches(markdown);

        for (int i = 0; i < matches.Count; i++)
        {
            var match = matches[i];
            int bodyStart = match.Index + match.Length;
            int bodyEnd = i + 1 < matches.Count ? matches[i + 1].Index : markdown.Length;
            string body = markdown[bodyStart..bodyEnd].Trim();

            string version = match.Groups["version"].Value.Trim();
            string? date = match.Groups["date"].Success ? match.Groups["date"].Value.Trim() : null;

            entries.Add(new ChangelogEntry(version, date, body));
        }

        return entries;
    }
}
