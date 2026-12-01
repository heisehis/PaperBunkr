using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services.LibrarySearch;

internal sealed class SuggestionCandidateList
{
    private readonly string[] _values;
    private readonly string[] _normalized;

    private readonly string _blob;
    private readonly int[] _offsets;

    public static readonly SuggestionCandidateList Empty = new(Array.Empty<string>());

    public SuggestionCandidateList(IEnumerable<string> values)
    {
        var list = new List<string>(values);
        var normalized = new string[list.Count];
        for (int i = 0; i < normalized.Length; i++)
        {
            normalized[i] = LibrarySearchIndex.Normalize(list[i]);
        }

        var valueArray = list.ToArray();
        Array.Sort(normalized, valueArray, StringComparer.Ordinal);
        _values = valueArray;
        _normalized = normalized;

        var builder = new System.Text.StringBuilder(normalized.Sum(n => n.Length + 1));
        _offsets = new int[normalized.Length];
        for (int i = 0; i < normalized.Length; i++)
        {
            builder.Append(LibrarySearchIndex.Separator);
            _offsets[i] = builder.Length;
            builder.Append(normalized[i]);
        }

        _blob = builder.ToString();
    }

    public int Count => _values.Length;

    public IReadOnlyList<string> Rank(string trimmedQuery, int max)
    {
        var results = new List<string>(Math.Min(max, 16));
        if (trimmedQuery.Length == 0 || max <= 0 || _values.Length == 0)
        {
            return results;
        }

        string query = LibrarySearchIndex.Normalize(trimmedQuery);

        int low = 0;
        int high = _normalized.Length;
        while (low < high)
        {
            int mid = low + ((high - low) / 2);
            if (string.CompareOrdinal(_normalized[mid], query) < 0)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        int prefixStart = low;
        int prefixEnd = prefixStart;
        while (prefixEnd < _normalized.Length && _normalized[prefixEnd].StartsWith(query, StringComparison.Ordinal))
        {
            if (results.Count < max)
            {
                results.Add(_values[prefixEnd]);
            }

            prefixEnd++;
            if (results.Count >= max)
            {
                return results;
            }
        }

        if (query.Contains(LibrarySearchIndex.Separator))
        {
            return results;
        }

        int position = 0;
        while (results.Count < max && position < _blob.Length)
        {
            int hit = _blob.IndexOf(query, position, StringComparison.Ordinal);
            if (hit < 0)
            {
                break;
            }

            int index = Array.BinarySearch(_offsets, hit);
            if (index < 0)
            {
                index = ~index - 1;
            }

            if (index < prefixStart || index >= prefixEnd)
            {
                results.Add(_values[index]);
            }

            position = index + 1 < _offsets.Length ? _offsets[index + 1] : _blob.Length;
        }

        return results;
    }
}
