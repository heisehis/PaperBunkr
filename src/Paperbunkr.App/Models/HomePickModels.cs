using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentIcons.Common;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed record HomeAfterItem(int SeriesId, int IssueId, string Label, Bitmap? Cover);

public sealed partial class LongboxPickViewModel : ObservableObject
{
    public LongboxPickViewModel(TodaysPick pick, SpotlightIssueSample sample, IReadOnlyList<HomeAfterItem> after)
    {
        Pick = pick;
        Sample = sample;
        After = after;
    }

    public TodaysPick Pick { get; }

    public SpotlightIssueSample Sample { get; }

    public IReadOnlyList<HomeAfterItem> After { get; }

    public int SeriesId => Pick.SeriesId;

    public int IssueId => Pick.IssueId;

    public string Reason => Pick.Reason;

    public string AfterLabel => Pick.AfterLabel;

    public string AfterNote => Pick.AfterNote;

    public bool HasAfter => After.Count > 0;

    public string GroupLabel => GroupName(Pick.Group);

    public bool IsNewArrival => Pick.Group == PickGroup.JustIn;

    public string SpineLabel => string.IsNullOrWhiteSpace(Sample.SeriesName) ? Sample.NumberLabel : $"{Sample.SeriesName} {Sample.NumberLabel}";

    public string Tooltip => string.IsNullOrWhiteSpace(Sample.SeriesName) ? Sample.Title : $"{Sample.SeriesName} · {Sample.Title}";

    public Symbol ReasonIcon => Pick.Icon switch
    {
        PickIcon.List => Symbol.TextBulletList,
        PickIcon.Arrived => Symbol.New,
        PickIcon.Spark => Symbol.Sparkle,
        PickIcon.Shuffle => Symbol.ArrowShuffle,
        _ => Symbol.ArrowRight,
    };

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isGroupStart;

    public static string GroupName(PickGroup group) => group switch
    {
        PickGroup.NextUp => "Next up",
        PickGroup.JustIn => "Just in",
        PickGroup.Try => "Try",
        _ => "Wildcard",
    };

    public static LongboxPickViewModel Create(TodaysPick pick, IReadOnlyDictionary<int, Issue> issuesById)
    {
        var issue = issuesById[pick.IssueId];
        var sample = SpotlightIssueSample.FromIssue(issue, pick.Group == PickGroup.JustIn);
        var after = pick.After
            .Select(a => new HomeAfterItem(a.SeriesId, a.IssueId, a.Label,
                issuesById.TryGetValue(a.IssueId, out var next) ? CoverImageCache.Get(next.Id, next.FilePath, next.FileSize) : null))
            .ToList();
        return new LongboxPickViewModel(pick, sample, after);
    }
}

public sealed record HomeArrivalTile(
    string Title,
    string MetaText,
    string? BadgeText,
    bool IsNew,
    bool IsBook,
    int? SeriesId,
    int? BookId,
    int? FirstIssueId,
    BookFormat? BookFormat,
    Avalonia.Media.IImage? CoverImage)
{
    public bool HasBadge => !string.IsNullOrEmpty(BadgeText);
}

public sealed record HomeArrivalDay(string Label, IReadOnlyList<HomeArrivalTile> Tiles);
