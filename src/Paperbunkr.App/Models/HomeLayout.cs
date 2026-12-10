using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Models;

public static class HomeSectionKey
{
    public const string Spotlight = "spotlight";
    public const string NeedsAttention = "needsAttention";
    public const string ContinueReading = "continueReading";
    public const string RecentlyAdded = "recentlyAdded";
    public const string Collections = "collections";
    public const string BecauseYouRead = "becauseYouRead";
    public const string ReadingList = "readingList";

    public const string UpNext = "upNext";

    public const string BookUpNext = "bookUpNext";

    public const string BookRecentlyAdded = "bookRecentlyAdded";

    public const string PullListThisWeek = "pullListThisWeek";

    public static IReadOnlyList<string> Default { get; } = new[]
    {
        Spotlight, NeedsAttention, ContinueReading, UpNext, PullListThisWeek, RecentlyAdded, BookUpNext, BookRecentlyAdded, Collections, BecauseYouRead, ReadingList,
    };

    public static string DisplayName(string key) => key switch
    {
        Spotlight => "Spotlight",
        NeedsAttention => "Needs attention",
        ContinueReading => "Continue reading",
        UpNext => "Up next",
        PullListThisWeek => "From your pull list this week",
        RecentlyAdded => "Recently added",
        BookUpNext => "Next in your book series",
        BookRecentlyAdded => "New books",
        Collections => "Collections",
        BecauseYouRead => "Because you read",
        ReadingList => "Try this reading list",
        _ => key,
    };
}

public sealed record HomeLayoutResult(IReadOnlyList<string> Order, IReadOnlyList<string> Visible, IReadOnlySet<string> Hidden);

public static class HomeLayout
{
    public static HomeLayoutResult Resolve(string? orderCsv, string? hiddenCsv)
    {
        var known = HomeSectionKey.Default;
        var order = Split(orderCsv).Where(known.Contains).Distinct().ToList();

        for (int i = 0; i < known.Count; i++)
        {
            string key = known[i];
            if (!order.Contains(key))
            {
                order.Insert(Math.Min(i, order.Count), key);
            }
        }

        var hidden = Split(hiddenCsv).Where(known.Contains).ToHashSet(StringComparer.Ordinal);
        return new HomeLayoutResult(order, order.Where(k => !hidden.Contains(k)).ToList(), hidden);
    }

    public static (string? OrderCsv, string? HiddenCsv) Serialize(IEnumerable<string> order, IEnumerable<string> hidden)
    {
        var orderList = order.ToList();
        var hiddenList = hidden.Where(orderList.Contains).ToList();
        string? orderCsv = orderList.SequenceEqual(HomeSectionKey.Default) ? null : string.Join(",", orderList);
        string? hiddenCsv = hiddenList.Count == 0 ? null : string.Join(",", orderList.Where(hiddenList.Contains));
        return (orderCsv, hiddenCsv);
    }

    private static IEnumerable<string> Split(string? csv)
        => string.IsNullOrWhiteSpace(csv)
            ? Array.Empty<string>()
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
