using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.LibrarySearch;

internal sealed class LibrarySearchIndex
{
    internal const char Separator = '';

    private static readonly int s_modeCount = Enum.GetValues<SearchMode>().Length;

    private readonly Dictionary<int, string>[] _issueText;
    private readonly Dictionary<int, string>[] _seriesText;

    private readonly Dictionary<int, int[]> _issueIdsBySeries;

    private LibrarySearchIndex(
        Dictionary<int, string>[] issueText,
        Dictionary<int, string>[] seriesText,
        Dictionary<int, int[]> issueIdsBySeries)
    {
        _issueText = issueText;
        _seriesText = seriesText;
        _issueIdsBySeries = issueIdsBySeries;
    }

    public static string Normalize(string text) => text.ToUpperInvariant();

    public static LibrarySearchIndex Build(IReadOnlyList<Series> allSeries, CancellationToken cancellationToken = default)
    {
        var issueText = new Dictionary<int, string>[s_modeCount];
        var seriesText = new Dictionary<int, string>[s_modeCount];
        for (int m = 0; m < s_modeCount; m++)
        {
            issueText[m] = new Dictionary<int, string>();
            seriesText[m] = new Dictionary<int, string>();
        }

        var issueIdsBySeries = new Dictionary<int, int[]>(allSeries.Count);
        var builder = new StringBuilder(256);
        var modes = Enum.GetValues<SearchMode>();

        foreach (var series in allSeries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string seriesModeText = SeriesLevelText(series, includePublisherAndGenre: false, builder);
            if (seriesModeText.Length > 0)
            {
                seriesText[(int)SearchMode.Series][series.Id] = seriesModeText;
            }

            string allModeText = SeriesLevelText(series, includePublisherAndGenre: true, builder);
            if (allModeText.Length > 0)
            {
                seriesText[(int)SearchMode.All][series.Id] = allModeText;
            }

            var ids = new int[series.Issues.Count];
            int position = 0;
            foreach (var issue in series.Issues)
            {
                ids[position++] = issue.Id;
                foreach (var mode in modes)
                {
                    string text = JoinBundle(SearchFieldBundleCatalog.IssueFieldSelectors[mode](issue), builder);
                    if (text.Length > 0)
                    {
                        issueText[(int)mode][issue.Id] = text;
                    }
                }
            }

            issueIdsBySeries[series.Id] = ids;
        }

        return new LibrarySearchIndex(issueText, seriesText, issueIdsBySeries);
    }

    private static string SeriesLevelText(Series series, bool includePublisherAndGenre, StringBuilder builder)
    {
        builder.Clear();
        Append(builder, series.Name);
        foreach (var title in series.Titles)
        {
            Append(builder, title.Value);
        }

        if (includePublisherAndGenre)
        {
            Append(builder, series.Publisher);
            Append(builder, series.Genre);
        }

        return builder.ToString();
    }

    private static string JoinBundle(IEnumerable<string?> fields, StringBuilder builder)
    {
        builder.Clear();
        foreach (string? field in fields)
        {
            Append(builder, field);
        }

        return builder.ToString();
    }

    private static void Append(StringBuilder builder, string? field)
    {
        if (string.IsNullOrEmpty(field))
        {
            return;
        }

        if (builder.Length > 0)
        {
            builder.Append(Separator);
        }

        builder.Append(Normalize(field));
    }

    public bool SeriesLevelMatches(int seriesId, SearchMode mode, string normalizedQuery) =>
        _seriesText[(int)ResolveMode(mode)].TryGetValue(seriesId, out string? text)
        && text.Contains(normalizedQuery, StringComparison.Ordinal);

    public bool IssueMatches(int issueId, SearchMode mode, string normalizedQuery) =>
        _issueText[(int)ResolveMode(mode)].TryGetValue(issueId, out string? text)
        && text.Contains(normalizedQuery, StringComparison.Ordinal);

    public bool SeriesMatches(int seriesId, SearchMode mode, string normalizedQuery)
    {
        if (SeriesLevelMatches(seriesId, mode, normalizedQuery))
        {
            return true;
        }

        if (!_issueIdsBySeries.TryGetValue(seriesId, out int[]? ids))
        {
            return false;
        }

        foreach (int issueId in ids)
        {
            if (IssueMatches(issueId, mode, normalizedQuery))
            {
                return true;
            }
        }

        return false;
    }

    private static SearchMode ResolveMode(SearchMode mode) =>
        (int)mode >= 0 && (int)mode < s_modeCount ? mode : SearchMode.All;
}
