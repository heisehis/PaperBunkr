using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Services;

public sealed class PublisherIconIndex
{
    private static readonly Regex EraRegex = new(
        @"^(?<base>.*?)\s*\(\s*(?<start>\d{4})(?:_(?<sm>\d{2}))?\s*(?:-\s*(?<end>\d{4})(?:_(?<em>\d{2}))?)?\s*\)$",
        RegexOptions.Compiled);

    private sealed class Entry
    {
        public string? Undated;
        public readonly List<(int Start, int End, bool MonthOnly, string File)> Eras = new();
    }

    private readonly Dictionary<string, Entry> _byKey = new(StringComparer.OrdinalIgnoreCase);

    public int FileCount { get; private set; }

    public static PublisherIconIndex Build(IEnumerable<string> fileNames, string? mapIni = null)
    {
        var index = new PublisherIconIndex();

        var files = fileNames
            .Where(f => IsImage(f))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        index.FileCount = files.Count;

        foreach (string file in files)
        {
            foreach (string part in SplitKeys(Path.GetFileNameWithoutExtension(file)))
            {
                index.Add(part, file);
            }
        }

        if (!string.IsNullOrWhiteSpace(mapIni))
        {
            var known = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            foreach (string raw in mapIni.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.Length == 0 || line[0] == ';' || eq <= 0)
                {
                    continue;
                }

                string file = line[..eq].Trim();
                if (known.Contains(file))
                {
                    string actual = files.First(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
                    foreach (string part in SplitKeys(line[(eq + 1)..].Trim()))
                    {
                        index.Add(part, actual);
                    }
                }
            }
        }

        return index;
    }

    private static bool IsImage(string file) =>
        file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
        || file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
        || file.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> SplitKeys(string value) =>
        value.Split('#', ',').Select(p => p.Trim()).Where(p => p.Length > 0);

    private void Add(string key, string file)
    {
        Match m = EraRegex.Match(key);
        if (m.Success && m.Groups["base"].Value.Length > 0)
        {
            int startYear = int.Parse(m.Groups["start"].Value);
            int? startMonth = m.Groups["sm"].Success ? Math.Clamp(int.Parse(m.Groups["sm"].Value), 1, 12) : null;
            bool isRange = m.Groups["end"].Success;
            int endYear = isRange ? int.Parse(m.Groups["end"].Value) : startYear;
            int? endMonth = m.Groups["em"].Success ? Math.Clamp(int.Parse(m.Groups["em"].Value), 1, 12) : null;

            bool monthOnly = !isRange && startMonth is not null;
            int start = startYear * 12 + (startMonth ?? 1) - 1;
            int end = monthOnly ? start : endYear * 12 + (endMonth ?? 12) - 1;
            if (end < start)
            {
                (start, end) = (end, start);
            }

            foreach (string k in KeyForms(m.Groups["base"].Value))
            {
                EntryFor(k).Eras.Add((start, end, monthOnly, file));
            }

            return;
        }

        foreach (string k in KeyForms(key))
        {
            Entry e = EntryFor(k);
            e.Undated ??= file;
        }
    }

    private static IEnumerable<string> KeyForms(string name)
    {
        string lower = name.Trim().ToLowerInvariant();
        yield return lower;
        string normalised = MarkResolver.NormalisePublisher(lower);
        if (normalised.Length > 0 && normalised != lower)
        {
            yield return normalised;
        }
    }

    private Entry EntryFor(string key)
    {
        if (!_byKey.TryGetValue(key, out Entry? e))
        {
            _byKey[key] = e = new Entry();
        }

        return e;
    }

    private static IEnumerable<string> Expand(IEnumerable<string> names) =>
        names.SelectMany(n => KeyForms(n)).Distinct(StringComparer.OrdinalIgnoreCase);

    public string? FindEra(IEnumerable<string> names, int year, int? month = null)
    {
        foreach (string name in Expand(names))
        {
            if (!_byKey.TryGetValue(name, out Entry? e))
            {
                continue;
            }

            if (month is >= 1 and <= 12)
            {
                int ym = year * 12 + month.Value - 1;
                foreach (var era in e.Eras)
                {
                    if (ym >= era.Start && ym <= era.End)
                    {
                        return era.File;
                    }
                }
            }

            int yearStart = year * 12, yearEnd = yearStart + 11;
            foreach (var era in e.Eras)
            {
                if (!era.MonthOnly && era.Start <= yearEnd && era.End >= yearStart)
                {
                    return era.File;
                }
            }
        }

        return null;
    }

    public string? FindUndated(IEnumerable<string> names)
    {
        foreach (string name in Expand(names))
        {
            if (_byKey.TryGetValue(name, out Entry? e) && e.Undated is not null)
            {
                return e.Undated;
            }
        }

        return null;
    }

    public string? FindNewestEra(IEnumerable<string> names)
    {
        foreach (string name in Expand(names))
        {
            if (_byKey.TryGetValue(name, out Entry? e) && e.Eras.Count > 0)
            {
                return e.Eras.OrderByDescending(x => x.End).ThenByDescending(x => x.Start).ThenBy(x => x.File, StringComparer.Ordinal).First().File;
            }
        }

        return null;
    }
}
