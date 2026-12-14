using System;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public partial class SmartResultCard : ObservableObject, ITileProgressSource
{
    public double ReadFraction => Progress;

    public bool IsRightToLeft => false;

    public SmartListTargetKind Kind { get; init; }

    public int Id { get; init; }

    public int SeriesId { get; init; }

    public required string Name { get; init; }

    public string Caption { get; init; } = string.Empty;

    public string SortName { get; init; } = string.Empty;

    public float SortNumber { get; init; }

    public int SortValue { get; init; }

    public DateTime SortDate { get; init; }

    public float SortRating { get; init; }

    public string? CoverKey { get; init; }

    public Bitmap? CoverImage { get; init; }

    public bool HasBitmapCover => CoverImage is not null;

    public IBrush CoverBrush { get; init; } = Brushes.Gray;

    public int Badge { get; init; }

    public bool HasBadge => Badge > 0;

    public double Progress { get; init; }

    public bool IsFinished { get; init; }

    public bool HasProgress => Progress > 0 && !IsFinished;

    public string ReadLabel => IsFinished ? "Re-read" : Progress > 0 ? "Continue" : "Read";

    public string AccessibleName => string.IsNullOrEmpty(Caption) ? Name : $"{Name}, {Caption}";

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isSpotlit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWhy))]
    private string? _why;

    public bool HasWhy => !string.IsNullOrEmpty(Why);
}
