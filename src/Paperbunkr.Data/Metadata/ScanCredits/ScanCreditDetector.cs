using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.Data.Metadata.ScanCredits;

public static class ScanCreditDetector
{
    private static readonly Regex Bracketed = new(@"[\(\[]([^()\[\]]*)[\)\]]", RegexOptions.Compiled);
    private static readonly Regex Word = new(@"[^\s_\-|/,.&]+", RegexOptions.Compiled);
    private static readonly Regex Parenthetical = new(@"\(([^()]*)\)", RegexOptions.Compiled);

    public static string? Detect(string? fileName, IReadOnlyCollection<string> knownValues, ScanCreditCatalog? catalog = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        catalog ??= ScanCreditCatalog.Default;
        string name = StripComicExtension(fileName);
        var known = new HashSet<string>(knownValues.Select(v => v.Trim()).Where(v => v.Length > 0), StringComparer.OrdinalIgnoreCase);

        foreach (string candidate in Candidates(name).Reverse())
        {
            string? credit = Credit(candidate, catalog);
            if (credit is not null && !known.Contains(credit) && !known.Contains(candidate.Trim()))
            {
                return credit;
            }
        }

        foreach (string scanner in catalog.Scanners)
        {
            if (Regex.IsMatch(name, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(scanner)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                return scanner;
            }
        }

        return null;
    }

    public static string? Detect(Issue issue, ScanCreditCatalog? catalog = null) =>
        string.IsNullOrEmpty(issue.FilePath) ? null : Detect(Path.GetFileName(issue.FilePath), KnownValuesOf(issue), catalog);

    public static string? Merge(string? scanInformation, string credit)
    {
        var entries = (scanInformation ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (entries.Contains(credit, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        entries.Add(credit);
        entries.Sort(StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", entries);
    }

    public static IReadOnlyCollection<string> KnownValuesOf(Issue issue)
    {
        var values = new List<string>();
        foreach (Func<Issue, string> selector in SmartListCatalog.TextSelectors
                     .Where(p => p.Key is not (SmartListField.File or SmartListField.FullPath or SmartListField.Directory or SmartListField.ScanInformation or SmartListField.Continuity))
                     .Select(p => p.Value))
        {
            string value = selector(issue);
            if (value.Length == 0)
            {
                continue;
            }

            values.Add(value);
            values.AddRange(value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        foreach (string? titled in new[] { issue.Series?.Name, issue.Title, issue.AlternateSeries })
        {
            values.AddRange(Parenthetical.Matches(titled ?? string.Empty).Select(m => m.Groups[1].Value));
        }

        return values;
    }

    private static IEnumerable<string> Candidates(string name)
    {
        foreach (Match match in Bracketed.Matches(name))
        {
            yield return match.Groups[1].Value;
        }

        int doubleUnderscore = name.LastIndexOf("__", StringComparison.Ordinal);
        if (doubleUnderscore >= 0 && doubleUnderscore + 2 < name.Length)
        {
            string tail = name[(doubleUnderscore + 2)..];
            if (!tail.Contains('(') && !tail.Contains('['))
            {
                yield return tail;
            }
        }
    }

    private static string? Credit(string candidate, ScanCreditCatalog catalog)
    {
        var words = Word.Matches(candidate).Where(w => !catalog.IsNoiseToken(w.Value)).ToList();
        if (words.Count == 0)
        {
            return null;
        }

        int start = words[0].Index;
        int end = words[^1].Index + words[^1].Length;
        string credit = candidate[start..end].Trim();

        string? knownName = catalog.Scanners.FirstOrDefault(s => string.Equals(s, candidate.Trim(' ', '_', ','), StringComparison.OrdinalIgnoreCase));
        if (knownName is not null)
        {
            return knownName;
        }

        return credit.Length >= 2 && credit.Any(char.IsLetter) ? credit : null;
    }

    private static string StripComicExtension(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        return extension.Length is > 1 and <= 5 && extension.Skip(1).All(char.IsLetterOrDigit) ? fileName[..^extension.Length] : fileName;
    }
}
