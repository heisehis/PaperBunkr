using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.LibrarySearch;

internal sealed class LibraryProjectionEntry
{
    public required Series Series { get; init; }
    public required SeriesCardSample Card { get; init; }
    public required IssueListRow[] IssueRows { get; init; }
}

internal sealed class LibraryProjection
{
    private LibraryProjection(LibraryProjectionEntry[] entries, LibrarySearchIndex index, long dataVersion)
    {
        Entries = entries;
        Index = index;
        DataVersion = dataVersion;
    }

    public IReadOnlyList<LibraryProjectionEntry> Entries { get; }

    public LibrarySearchIndex Index { get; }

    public long DataVersion { get; }

    public static LibraryProjection Build(
        IReadOnlyList<Series> allSeries,
        IReadOnlyList<VirtualTagDefinition> virtualTags,
        long dataVersion,
        CancellationToken cancellationToken = default)
    {
        var entries = new LibraryProjectionEntry[allSeries.Count];
        for (int i = 0; i < entries.Length; i++)
        {
            if ((i & 63) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            entries[i] = BuildEntry(allSeries[i], virtualTags);
        }

        var index = LibrarySearchIndex.Build(allSeries, cancellationToken);
        return new LibraryProjection(entries, index, dataVersion);
    }

    private static LibraryProjectionEntry BuildEntry(Series series, IReadOnlyList<VirtualTagDefinition> virtualTags)
    {
        var rows = new IssueListRow[series.Issues.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = IssueListRow.FromIssue(series.Issues[i], series, isSelected: null, virtualTags);
        }

        return new LibraryProjectionEntry
        {
            Series = series,
            Card = SeriesCardSample.FromSeries(series),
            IssueRows = rows,
        };
    }

    public LibraryProjection WithSeriesRebuilt(Series series, IReadOnlyList<VirtualTagDefinition> virtualTags)
    {
        int position = -1;
        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i].Series.Id == series.Id)
            {
                position = i;
                break;
            }
        }

        if (position < 0)
        {
            return this;
        }

        var copy = Entries.ToArray();
        copy[position] = BuildEntry(series, virtualTags);
        return new LibraryProjection(copy, Index, DataVersion);
    }
}
