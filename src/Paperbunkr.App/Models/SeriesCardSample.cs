using System;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public sealed partial class SeriesCardSample : ObservableObject, ISelectableCard, IVariableWidthTile, ICoverKeyProvider, ITileProgressSource, IPlaceholderCoverSource
{
    [ObservableProperty]
    private bool _isPreviewed;

    double IVariableWidthTile.PreferredWidth => PanoramaCellWidth;

    int ISelectableCard.Id => SeriesId;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string? _membershipNote;

    [ObservableProperty]
    private bool _isEditingNote;

    partial void OnMembershipNoteChanged(string? value) => OnPropertyChanged(nameof(HasMembershipNote));

    public bool HasMembershipNote => !string.IsNullOrWhiteSpace(MembershipNote);

    public const double PanoramaHeight = 146;
    public const double PanoramaMinWidth = 88;
    public const double PanoramaMaxWidth = 320;
    public const double DefaultCoverAspectRatio = 2.0 / 3.0;

    public const double PanoramaRingGutter = 5;

    public int SeriesId { get; init; }
    public required string Title { get; init; }
    public required string Name { get; init; }
    public required string Sub { get; init; }
    public string? Publisher { get; init; }

    public int? PublisherYear { get; init; }
    public required string ContentTypeLabel { get; init; }

    public string? SeriesStatusLabel { get; init; }
    public string? ReadingStatusLabel { get; init; }
    public string? ReadingDirectionLabel { get; init; }

    public bool IsMangaFamily => ContentTypeLabel is "Manga" or "Manhua" or "Manhwa";
    public int IssueCount { get; init; }

    public string IssueCountLabel => FormatIssueCount(IssueCount);

    public static string FormatIssueCount(int count) => count == 1 ? "1 issue" : $"{count:N0} issues";

    public bool IsRecentlyAdded =>
        LastAddedTime is DateTime added && DateTime.UtcNow - added <= TimeSpan.FromDays(7);

    public int UnreadCount { get; init; }
    public bool HasUnread => UnreadCount > 0;

    public bool IsAllRead { get; init; }

    public bool HasMultipleIssues => IssueCount > 1;

    public string? CoverTitle => Name;
    public double ReadFraction => IssueCount <= 0 ? 0.0 : Math.Clamp((IssueCount - UnreadCount) / (double)IssueCount, 0.0, 1.0);
    public bool IsFinished => IssueCount > 0 && UnreadCount <= 0;
    public bool IsRightToLeft => ReadingDirectionLabel == "RightToLeft";
    public bool Missing { get; init; }
    public required IBrush CoverBrush { get; init; }

    public DateTime? LastAddedTime { get; init; }
    public DateTime? LastOpenedTime { get; init; }
    public long TotalFileSize { get; init; }

    public string? LanguageIso { get; init; }

    public int? ContinueReadingIssueId { get; init; }

    public string? ContinueReadingNumber { get; init; }

    public bool HasNextTag => ContinueReadingNumber is not null && !IsAllRead && IssueCount > 0;

    public int? ContinueReadingPage { get; init; }

    public string ContinueLabel
    {
        get
        {
            string issue = ContinueReadingNumber is { } number ? $"Issue {number} of {IssueCount}" : IssueCountLabel;
            return ContinueReadingPage is int page ? $"{issue} · p. {page}" : issue;
        }
    }

    public string ContinueAccessibleName => $"Continue {Name}, {ContinueLabel}";

    public string? Summary { get; init; }

    private const int SynopsisMaxLength = 320;

    public string? SynopsisExcerpt => string.IsNullOrWhiteSpace(Summary)
        ? RepresentativeRow.SummaryExcerpt
        : Summary.Length <= SynopsisMaxLength ? Summary : Summary[..SynopsisMaxLength] + "…";

    public bool HasSynopsis => !string.IsNullOrEmpty(SynopsisExcerpt);

    public bool HasContinueReading => ContinueReadingIssueId is not null;
    public bool HasPublisher => !string.IsNullOrWhiteSpace(Publisher);
    public bool HasLanguage => !string.IsNullOrWhiteSpace(LanguageIso);

    public bool HasFile { get; init; }

    public bool IsRemote { get; init; }

    public string? RemoteSourceName { get; init; }

    public double PanoramaWidth { get; init; }

    public double PanoramaCellWidth => PanoramaWidth + (2 * PanoramaRingGutter);

    public const double HeroCoverWidth = 118;

    public double HeroCoverHeight => PanoramaWidth > 0 ? HeroCoverWidth * PanoramaHeight / PanoramaWidth : HeroCoverWidth * 1.5;

    public string? TotalSizeLabel => TotalFileSize > 0 ? IssueListFieldCatalog.FormatFileSize(TotalFileSize) : null;
    public string? LastOpenedLabel => LastOpenedTime?.ToString("d MMM yyyy", System.Globalization.CultureInfo.CurrentCulture);
    public string? LastAddedLabel => LastAddedTime?.ToString("d MMM yyyy", System.Globalization.CultureInfo.CurrentCulture);
    public bool HasTotalSize => TotalSizeLabel is not null;
    public bool HasLastOpened => LastOpenedLabel is not null;
    public bool HasLastAdded => LastAddedLabel is not null;
    public bool HasDetails => HasTotalSize || HasLastOpened || HasLastAdded;

    public string DetailsHint => string.Join(" · ", new[] { TotalSizeLabel, LastOpenedLabel is null ? null : $"opened {LastOpenedLabel}" }.Where(s => !string.IsNullOrEmpty(s)));

    public int? CoverIssueId { get; init; }

    public required IssueListRow RepresentativeRow { get; init; }

    public string? CoverKey { get; init; }

    public string? FanKeyLeft { get; init; }

    public string? FanKeyRight { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownFanKeyLeft), nameof(ShownFanKeyRight))]
    private bool _isFanned;

    public string? ShownFanKeyLeft => IsFanned ? FanKeyLeft : null;

    public string? ShownFanKeyRight => IsFanned ? FanKeyRight : null;

    private static string?[] FanKeys(Series series, Issue? coverIssue)
    {
        var keys = series.Issues.OrderByNumber()
            .Where(i => i.Id != coverIssue?.Id && !string.IsNullOrEmpty(i.FilePath))
            .OrderBy(i => i.HasBeenRead())
            .Take(2)
            .Select(i => (string?)CoverFingerprint.Stem(i.Id, i.FilePath, i.FileSize))
            .ToList();
        return [keys.ElementAtOrDefault(0), keys.ElementAtOrDefault(1) ?? keys.ElementAtOrDefault(0)];
    }

    public static IBrush Gradient(string fromHex, string toHex) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse(fromHex), 0),
            new GradientStop(Color.Parse(toHex), 1),
        },
    }.ToImmutable();

    private static readonly (string From, string To)[] s_palette =
    {
        ("#3a2f45", "#8a4a2e"),
        ("#1e3a3f", "#2f7d6a"),
        ("#442a1c", "#c9803f"),
        ("#26313f", "#4a6b8a"),
        ("#3f2130", "#a34a5c"),
        ("#1f2a1c", "#5c8a4a"),
        ("#2a2333", "#6a5ca3"),
        ("#332118", "#8a5a2e"),
    };

    private static uint StableHash(string value)
    {
        uint hash = 2166136261;
        foreach (char c in value)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return hash;
    }

    public static IBrush CoverBrushFor(string seriesName) =>
        s_paletteBrushes[StableHash(seriesName) % (uint)s_paletteBrushes.Length];

    private static readonly IBrush[] s_paletteBrushes = BuildPaletteBrushes();

    private static IBrush[] BuildPaletteBrushes()
    {
        var brushes = new IBrush[s_palette.Length];
        for (int i = 0; i < brushes.Length; i++)
        {
            brushes[i] = Gradient(s_palette[i].From, s_palette[i].To);
        }

        return brushes;
    }

    public static double ComputePanoramaWidth(double aspectRatio) =>
        Math.Clamp(aspectRatio * PanoramaHeight, PanoramaMinWidth, PanoramaMaxWidth);

    internal static string ReadingCaption(int total, int unread) =>
        unread <= 0 && total > 0 ? $"all {total} read"
        : unread >= total ? FormatIssueCount(total)
        : unread <= 3 ? $"only {unread} left"
        : $"{total - unread} of {total} read";

    public static SeriesCardSample FromSeries(Series series)
    {
        int unreadCount = series.Issues.Count(i => i.LastPageRead is null or 0);

        var inProgress = series.Issues.Where(i => i.IsInProgress()).OrderByDescending(i => i.OpenedTime ?? DateTime.MinValue).FirstOrDefault();
        var continueIssue = inProgress ?? series.Issues.OrderByNumber().FirstOrDefault(i => i.LastPageRead is null or 0);

        var coverIssue = series.Issues.FirstOrDefault(i => i.Id == series.CoverIssueId)
            ?? series.Issues.OrderByNumber().FirstOrDefault();

        double aspectRatio = coverIssue?.CoverAspectRatio
            ?? (coverIssue is not null ? CoverAspectRatioStore.Get(coverIssue.Id) : null)
            ?? DefaultCoverAspectRatio;

        SeriesMetaFields metaFields = SeriesMetaFields.FromSeries(series);
        string? publisher = metaFields.Publisher;

        string?[] fanKeys = FanKeys(series, coverIssue);

        return new SeriesCardSample
        {
            FanKeyLeft = fanKeys[0],
            FanKeyRight = fanKeys[1],
            SeriesId = series.Id,
            Title = series.Name.ToUpperInvariant(),
            Name = series.Name,
            RepresentativeRow = coverIssue is not null
                ? IssueListRow.FromIssue(coverIssue, series)
                : new IssueListRow
                {
                    SeriesId = series.Id,
                    SeriesName = series.Name,
                    Title = series.Name,
                    CoverBrush = CoverBrushFor(series.Name),
                    ContentTypeLabel = series.ContentType.ToString(),
                    SeriesStatusLabel = series.Status.ToString(),
                    ReadingStatusLabel = series.ReadingStatus.ToString(),
                    ReadingDirectionLabel = series.ReadingMode.ToString(),
                    Publisher = publisher,
                    PanoramaWidth = ComputePanoramaWidth(aspectRatio),
                },
            Sub = series.RemoteSourceId is null
                ? $"{series.ContentType} · {ReadingCaption(series.Issues.Count, unreadCount)}"
                : $"{series.ContentType} · {FormatIssueCount(series.Issues.Count)} · on {series.RemoteSource?.DisplayName ?? "remote library"}",
            IsRemote = series.RemoteSourceId is not null,
            RemoteSourceName = series.RemoteSource?.DisplayName,
            Publisher = publisher,
            PublisherYear = metaFields.YearValue,
            ContentTypeLabel = series.ContentType.ToString(),
            SeriesStatusLabel = series.Status.ToString(),
            ReadingStatusLabel = series.ReadingStatus.ToString(),
            ReadingDirectionLabel = series.ReadingMode.ToString(),
            IssueCount = series.Issues.Count,
            UnreadCount = unreadCount,
            IsAllRead = series.Issues.Count > 0 && series.Issues.All(i => i.HasBeenRead()),
            Missing = series.Issues.Any(i => i.FileIsMissing),
            HasFile = series.RemoteSourceId is not null || series.Issues.Any(i => !string.IsNullOrEmpty(i.FilePath)),
            CoverBrush = CoverBrushFor(series.Name),
            CoverIssueId = coverIssue?.Id,
            CoverKey = series.CustomCoverPath is { Length: > 0 } seriesCoverPath
                && System.IO.File.Exists(Paperbunkr.App.Services.Covers.CustomSeriesCoverPaths.GetPath(seriesCoverPath))
                ? $"series:{series.Id}"
                : coverIssue is null
                ? null
                : CoverFingerprint.Stem(coverIssue.Id, coverIssue.FilePath, coverIssue.FileSize),
            PanoramaWidth = ComputePanoramaWidth(aspectRatio),
            LastAddedTime = series.Issues.Select(i => i.AddedTime).Max(),
            LastOpenedTime = series.Issues.Select(i => i.OpenedTime).Max(),
            TotalFileSize = series.Issues.Sum(i => i.FileSize ?? 0),
            LanguageIso = coverIssue?.LanguageISO,
            ContinueReadingIssueId = continueIssue?.Id,
            ContinueReadingNumber = string.IsNullOrWhiteSpace(continueIssue?.EffectiveNumber()) ? null : continueIssue!.EffectiveNumber(),
            ContinueReadingPage = inProgress?.LastPageRead + 1,
            Summary = series.Summary,
        };
    }
}
