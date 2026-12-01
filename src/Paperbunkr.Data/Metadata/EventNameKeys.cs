using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Metadata;

public static class EventNameKeys
{
    private static readonly Regex YearSuffix = new(@"\s*\((?:19|20)\d{2}\)\s*$", RegexOptions.Compiled);

    private static readonly Regex PrefixForm = new(@"^\s*(?<prefix>[^:–—]+?)\s*(?::|\s[-–—]\s)\s*(?<rest>.+?)\s*$", RegexOptions.Compiled);

    public static string Key(string name) => TitleNormalizer.StripDown(name).ToLowerInvariant();

    public static HashSet<string> For(string name, IEnumerable<string> memberSeriesNames, IEnumerable<string>? aliasKeys = null)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        AddVariants(keys, name, memberSeriesNames as IReadOnlyCollection<string> ?? memberSeriesNames.ToList());
        foreach (string alias in aliasKeys ?? Enumerable.Empty<string>())
        {
            if (!string.IsNullOrEmpty(alias))
            {
                keys.Add(alias);
            }
        }

        keys.Remove(string.Empty);
        return keys;
    }

    public static string? WithoutSeriesPrefix(string name, IEnumerable<string> memberSeriesNames)
    {
        var match = PrefixForm.Match(name);
        if (!match.Success)
        {
            return null;
        }

        string prefix = YearSuffix.Replace(match.Groups["prefix"].Value, string.Empty).Trim();
        foreach (string series in memberSeriesNames)
        {
            string seriesName = YearSuffix.Replace(series, string.Empty).Trim();
            if (seriesName.Length > 0 && TitleNormalizer.NamesMatch(prefix, seriesName, ignoreVolume: true))
            {
                return match.Groups["rest"].Value.Trim();
            }
        }

        return null;
    }

    private static void AddVariants(HashSet<string> keys, string name, IReadOnlyCollection<string> memberSeriesNames)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        keys.Add(Key(name));
        string withoutYear = YearSuffix.Replace(name, string.Empty).Trim();
        keys.Add(Key(withoutYear));
        if (WithoutSeriesPrefix(withoutYear, memberSeriesNames) is { Length: > 0 } rest)
        {
            keys.Add(Key(rest));
            keys.Add(Key(YearSuffix.Replace(rest, string.Empty).Trim()));
        }
    }
}
