using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed record ReadingListSpine(bool IsRead, bool IsNext);

public sealed class ReadingListSpotlightSample
{
    public int ReadingListId { get; init; }
    public required string Name { get; init; }
    public required string Synopsis { get; init; }
    public required IReadOnlyList<string> Tags { get; init; }
    public int FirstUnreadIssueId { get; init; }

    public IReadOnlyList<ReadingListSpine> Spines { get; init; } = new List<ReadingListSpine>();

    public string ActionLabel { get; init; } = "Start the list";
    public required IBrush CoverBrush { get; init; }
    public Bitmap? CoverImage { get; init; }

    public static ReadingListSpotlightSample FromReadingList(ReadingList list)
    {
        var orderedItems = list.Items.OrderBy(i => i.SortOrder).ToList();
        var firstIssue = orderedItems.FirstOrDefault()?.Issue;
        string firstSeriesName = firstIssue?.Series?.Name ?? string.Empty;

        string synopsis = !string.IsNullOrWhiteSpace(list.Description)
            ? list.Description!
            : $"A {list.Items.Count}-issue reading order starting with {firstSeriesName}.";

        var genreFrequency = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var item in orderedItems)
        {
            if (item.Issue is null)
            {
                continue;
            }

            foreach (string token in TextTokenizer.Tokenize(item.Issue.JoinedGenre()))
            {
                genreFrequency[token] = genreFrequency.GetValueOrDefault(token) + 1;
            }
        }

        var tags = genreFrequency
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Take(5)
            .Select(kv => kv.Key)
            .ToList();

        int firstUnreadIssueId = orderedItems
            .Select(i => i.Issue)
            .FirstOrDefault(i => i is not null && i.IsUnread())?.Id ?? 0;

        bool nextTaken = false;
        var spines = new List<ReadingListSpine>();
        foreach (var item in orderedItems)
        {
            bool read = item.Issue is not null && item.Issue.HasBeenRead();
            bool next = !read && !nextTaken && item.Issue is not null && item.Issue.IsUnread();
            nextTaken |= next;
            spines.Add(new ReadingListSpine(read, next));
        }

        return new ReadingListSpotlightSample
        {
            Spines = spines,
            ActionLabel = spines.Any(x => x.IsRead) ? "Continue the list" : "Start the list",
            ReadingListId = list.Id,
            Name = list.Name,
            Synopsis = synopsis,
            Tags = tags,
            FirstUnreadIssueId = firstUnreadIssueId,
            CoverBrush = SeriesCardSample.CoverBrushFor(firstSeriesName),
            CoverImage = firstIssue is not null
                ? CoverImageCache.Get(firstIssue.Id, firstIssue.FilePath, firstIssue.FileSize)
                : null,
        };
    }
}
