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

    public const string NoneHidden = "none";

    public const string PullListThisWeek = "pullListThisWeek";

    public static IReadOnlyList<string> Default { get; } = new[]
    {
        Spotlight, NeedsAttention, ContinueReading, UpNext, RecentlyAdded, PullListThisWeek, BookUpNext, Collections, BecauseYouRead, ReadingList,
    };

    public static IReadOnlyList<string> DefaultHidden { get; } = new[] { NeedsAttention, ContinueReading, UpNext };

    public static string Description(string key) => key switch
    {
        Spotlight => "A longbox of picks: next up, new arrivals, a wildcard",
        NeedsAttention => "One run to finish, resume or complete",
        ContinueReading => "Comics and books you have open",
        UpNext => "Ranked next issues, with time left",
        PullListThisWeek => "Releases from your pull list",
        RecentlyAdded => "Comics and books added lately, by day",
        BookUpNext => "Next in your book series, and new books",
        Collections => "With one to pick up where you left off",
        BecauseYouRead => "Recommendations from what you opened",
        ReadingList => "A list with something left to read",
        _ => string.Empty,
    };

    public static string DisplayName(string key) => key switch
    {
        Spotlight => "Today's picks",
        NeedsAttention => "Needs attention",
        ContinueReading => "Continue reading",
        UpNext => "Up next",
        PullListThisWeek => "From your pull list this week",
        RecentlyAdded => "Just arrived",
        BookUpNext => "Book shelf",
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

        var hidden = string.IsNullOrWhiteSpace(hiddenCsv)
            ? HomeSectionKey.DefaultHidden.ToHashSet(StringComparer.Ordinal)
            : Split(hiddenCsv).Where(known.Contains).ToHashSet(StringComparer.Ordinal);
        return new HomeLayoutResult(order, order.Where(k => !hidden.Contains(k)).ToList(), hidden);
    }

    public static (string? OrderCsv, string? HiddenCsv) Serialize(IEnumerable<string> order, IEnumerable<string> hidden)
    {
        var orderList = order.ToList();
        var hiddenList = hidden.Where(orderList.Contains).ToList();
        string? orderCsv = orderList.SequenceEqual(HomeSectionKey.Default) ? null : string.Join(",", orderList);
        string? hiddenCsv = hiddenList.Count == 0
            ? HomeSectionKey.NoneHidden
            : hiddenList.ToHashSet(StringComparer.Ordinal).SetEquals(HomeSectionKey.DefaultHidden)
                ? null
                : string.Join(",", orderList.Where(hiddenList.Contains));
        return (orderCsv, hiddenCsv);
    }

    private static IEnumerable<string> Split(string? csv)
        => string.IsNullOrWhiteSpace(csv)
            ? Array.Empty<string>()
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
