using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class TrackerLinkSample : ObservableObject
{
    public required TrackingService Service { get; init; }
    public required string ExternalId { get; init; }
    public string? Url { get; init; }

    public string ServiceName => Service.ToString();

    public bool SupportsScore => true;

    public bool SupportsFinishDate => Service is TrackingService.AniList or TrackingService.MyAnimeList or TrackingService.MangaBaka or TrackingService.Kitsu;

    [ObservableProperty]
    private ReadingStatus _status;

    [ObservableProperty]
    private int? _chapterProgress;

    public string ChapterProgressText
    {
        get => ChapterProgress?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        set => ChapterProgress = int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : null;
    }

    partial void OnChapterProgressChanged(int? value) => OnPropertyChanged(nameof(ChapterProgressText));

    [ObservableProperty]
    private decimal? _score;

    public string ScoreText
    {
        get => Score?.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        set => Score = decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal d) ? d : null;
    }

    partial void OnScoreChanged(decimal? value) => OnPropertyChanged(nameof(ScoreText));

    [ObservableProperty]
    private DateOnly? _finishDate;

    public DateTimeOffset? FinishDateOffset
    {
        get => FinishDate is { } date ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null;
        set => FinishDate = value is { } offset ? DateOnly.FromDateTime(offset.UtcDateTime) : null;
    }

    partial void OnFinishDateChanged(DateOnly? value) => OnPropertyChanged(nameof(FinishDateOffset));

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _pushStatus;
}
