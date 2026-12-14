using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class QuickRateScreenViewModel : ViewModelBase
{
    private readonly System.Action _close;
    private readonly System.Func<PaperbunkrDbContext> _contextFactory;
    private readonly System.Action<int>? _enqueueMetadataWriteBack;
    private int? _issueId;

    public QuickRateScreenViewModel(System.Action close, System.Action<int>? enqueueMetadataWriteBack = null)
        : this(close, PaperbunkrDb.CreateContext, enqueueMetadataWriteBack)
    {
    }

    internal QuickRateScreenViewModel(System.Action close, System.Func<PaperbunkrDbContext> contextFactory, System.Action<int>? enqueueMetadataWriteBack = null)
    {
        _close = close;
        _contextFactory = contextFactory;
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack;
    }

    [ObservableProperty] private string _headerLabel = string.Empty;
    [ObservableProperty] private int? _rating;
    [ObservableProperty] private string _review = string.Empty;

    public string RatingText => Rating is { } r ? $"{r} of 5" : "Not rated";

    public bool Star1 => (Rating ?? 0) >= 1;
    public bool Star2 => (Rating ?? 0) >= 2;
    public bool Star3 => (Rating ?? 0) >= 3;
    public bool Star4 => (Rating ?? 0) >= 4;
    public bool Star5 => (Rating ?? 0) >= 5;

    partial void OnRatingChanged(int? value)
    {
        OnPropertyChanged(nameof(RatingText));
        OnPropertyChanged(nameof(Star1));
        OnPropertyChanged(nameof(Star2));
        OnPropertyChanged(nameof(Star3));
        OnPropertyChanged(nameof(Star4));
        OnPropertyChanged(nameof(Star5));
    }

    private static int? ToggleStar(int? current, int star) => current == star ? null : star;

    [RelayCommand] private void SetStar1() => Rating = ToggleStar(Rating, 1);
    [RelayCommand] private void SetStar2() => Rating = ToggleStar(Rating, 2);
    [RelayCommand] private void SetStar3() => Rating = ToggleStar(Rating, 3);
    [RelayCommand] private void SetStar4() => Rating = ToggleStar(Rating, 4);
    [RelayCommand] private void SetStar5() => Rating = ToggleStar(Rating, 5);

    public void Load(int issueId)
    {
        _issueId = issueId;
        using var context = _contextFactory();
        var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        HeaderLabel = $"{issue.Series?.Name ?? "Unknown Series"} #{issue.EffectiveNumber()}";
        Rating = issue.Rating.HasValue ? (int)issue.Rating.Value : null;
        Review = issue.Review ?? string.Empty;
    }

    [RelayCommand]
    private void Save()
    {
        if (_issueId is not int issueId)
        {
            _close();
            return;
        }

        using var context = _contextFactory();
        var issue = context.Issues.Include(i => i.Series).Include(i => i.Tags).FirstOrDefault(i => i.Id == issueId);
        if (issue is not null)
        {
            var before = MetadataFileFieldSnapshot.Capture(issue);
            float? oldRating = issue.Rating;

            issue.Rating = Rating.HasValue ? (float?)Rating.Value : null;
            issue.Review = string.IsNullOrWhiteSpace(Review) ? null : Review;
            context.SaveChanges();

            if (MetadataFileFieldSnapshot.Differ(before, MetadataFileFieldSnapshot.Capture(issue)))
            {
                _enqueueMetadataWriteBack?.Invoke(issueId);
            }

            if (oldRating != issue.Rating)
            {
                string detail = issue.Rating is float r ? $"Rating set to {(int)r}" : "Rating cleared";
                SeriesActivityLog.Record(context, issue.SeriesId, SeriesActivityEventKind.RatingChanged, detail, issue.Id);
                context.SaveChanges();
            }
        }

        _close();
    }

    [RelayCommand]
    private void Cancel() => _close();
}
