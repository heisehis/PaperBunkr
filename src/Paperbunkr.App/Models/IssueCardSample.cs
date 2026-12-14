using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public sealed partial class IssueCardSample : ObservableObject, ISelectableCard
{
    public ObservableCollection<DetailListCell> ListCells { get; } = new();

    public IssueListRow? Row { get; init; }

    public double CoverAspect { get; init; } = SeriesCardSample.DefaultCoverAspectRatio;

    public IReadOnlyList<string> CaptionLines { get; set; } = System.Array.Empty<string>();

    public bool ShowPosterStatus { get; set; } = true;
    public bool ShowPosterEdition { get; set; } = true;
    public bool ShowCardStatus { get; set; } = true;
    public bool ShowPosterReadStatus => ShowPosterStatus && IsRead;
    public bool ShowPosterProgressStatus => ShowPosterStatus && IsInProgress;
    public bool ShowPosterEditionRibbon => ShowPosterEdition && HasEditionRibbon;
    public bool ShowCardReadStatus => ShowCardStatus && IsRead;
    public bool ShowCardProgressStatus => ShowCardStatus && IsInProgress;
    public bool ShowCardUnreadStatus => ShowCardStatus && !IsRead && !IsInProgress;

    public string? CardHeadline { get; set; }

    public bool ShowCardTitle => !string.IsNullOrWhiteSpace(CardHeadline);

    public string CardSecondLine { get; set; } = string.Empty;

    public bool ShowCardProgress => !string.IsNullOrWhiteSpace(CardSecondLine);

    public double PosterCoverWidth { get; set; } = 92;
    public double PosterCoverHeight { get; set; } = 131;
    public double CardCoverWidth { get; set; } = 54;
    public double CardCoverHeight { get; set; } = 80;

    public void RefreshLayoutBindings()
    {
        foreach (string name in new[]
        {
            nameof(CaptionLines), nameof(ShowPosterReadStatus), nameof(ShowPosterProgressStatus), nameof(ShowPosterEditionRibbon),
            nameof(ShowCardReadStatus), nameof(ShowCardProgressStatus), nameof(ShowCardUnreadStatus),
            nameof(CardHeadline), nameof(ShowCardTitle), nameof(CardSecondLine), nameof(ShowCardProgress),
            nameof(PosterCoverWidth), nameof(PosterCoverHeight), nameof(CardCoverWidth), nameof(CardCoverHeight),
        })
        {
            OnPropertyChanged(name);
        }
    }

    public int Id { get; init; }

    [ObservableProperty]
    private bool _isReadingNow;

    [ObservableProperty]
    private bool _isNextUp;

    public int SeriesId { get; init; }

    public required string Title { get; init; }
    public bool IsUnread { get; init; }
    public required IBrush CoverBrush { get; init; }

    public Bitmap? CoverImage { get; init; }

    public int? CoverIssueId { get; init; }

    public string? CoverKey { get; init; }

    public string? FilePath { get; init; }

    public bool HasFile => !string.IsNullOrEmpty(FilePath);

    public string? Format { get; init; }

    public bool HasFormat => !string.IsNullOrWhiteSpace(Format);

    public bool HasEditionRibbon => EditionRibbonLabel is not null;

    public string? EditionRibbonLabel => NormalizeEditionLabel(Format);

    private static string? NormalizeEditionLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return value.Trim().ToLowerInvariant() switch
        {
            "annual" => "ANNUAL",
            "special" or "one shot" or "oneshot" => "SPECIAL",
            "omnibus" => "OMNIBUS",
            "trade paperback" or "tpb" => "TPB",
            "hardcover" or "hc" => "HC",
            "deluxe" => "DELUXE",
            "absolute" => "ABSOLUTE",
            _ => null,
        };
    }

    public string? FullTitle { get; init; }

    public string? ArcTitle { get; init; }

    public System.DateTime? CoverDate { get; init; }

    public float? Rating { get; init; }

    public bool IsRead { get; init; }

    public double ReadFraction { get; init; }

    public bool IsInProgress => ReadFraction is > 0 and < 1;

    public bool ShowProgressBar => IsInProgress && !IsRead;

    public IssueTileGlyph TileGlyph => IssueTileGlyphs.Resolve(IsRead, IsInProgress);

    public string CoverDateLabel => CoverDate?.ToString("MMM yyyy") ?? string.Empty;

    public string RatingLabel => Rating is > 0 ? new string('★', System.Math.Clamp((int)System.Math.Round(Rating.Value), 1, 5)) : "—";

    public string CardProgressLabel => IsInProgress ? $"{Title} · {(int)System.Math.Round(ReadFraction * 100)}%" : Title;

    public string CardActionLabel => IsInProgress ? "Continue" : IsRead ? "Re-read" : "Read";

    [ObservableProperty]
    private bool _isSelected;
}
