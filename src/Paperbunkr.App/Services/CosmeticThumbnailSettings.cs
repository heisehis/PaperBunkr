using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class CosmeticThumbnailSettings
{
    public static bool FadeInThumbnails { get; set; } = true;
    public static bool DogEarThumbnails { get; set; } = true;
    public static bool ShowToolTips { get; set; }
    public static bool NumericRatingThumbnails { get; set; } = true;

    private static bool _bindingSpine = true;
    private static bool _progressRing = true;
    private static bool _showSelectionCheckbox;
    private static bool _heroBackdrop = true;
    private static bool _seriesAccentColor;

    public static event Action? OverlaySettingsChanged;

    public static bool BindingSpine
    {
        get => _bindingSpine;
        set
        {
            if (_bindingSpine == value)
            {
                return;
            }

            _bindingSpine = value;
            OverlaySettingsChanged?.Invoke();
        }
    }

    public static bool ProgressRing
    {
        get => _progressRing;
        set
        {
            if (_progressRing == value)
            {
                return;
            }

            _progressRing = value;
            OverlaySettingsChanged?.Invoke();
        }
    }

    public static bool ShowSelectionCheckbox
    {
        get => _showSelectionCheckbox;
        set
        {
            if (_showSelectionCheckbox == value)
            {
                return;
            }

            _showSelectionCheckbox = value;
            OverlaySettingsChanged?.Invoke();
        }
    }

    public static bool HeroBackdrop
    {
        get => _heroBackdrop;
        set
        {
            if (_heroBackdrop == value)
            {
                return;
            }

            _heroBackdrop = value;
            OverlaySettingsChanged?.Invoke();
        }
    }

    public static bool SeriesAccentColor
    {
        get => _seriesAccentColor;
        set
        {
            if (_seriesAccentColor == value)
            {
                return;
            }

            _seriesAccentColor = value;
            OverlaySettingsChanged?.Invoke();
        }
    }

    public static void RefreshFrom(AppSettings settings)
    {
        FadeInThumbnails = settings.FadeInThumbnails;
        DogEarThumbnails = settings.DogEarThumbnails;
        ShowToolTips = settings.ShowToolTips;
        NumericRatingThumbnails = settings.NumericRatingThumbnails;
        BindingSpine = settings.BindingSpine;
        ProgressRing = settings.ProgressRing;
        ShowSelectionCheckbox = settings.ShowSelectionCheckbox;
        HeroBackdrop = settings.HeroBackdrop;
        SeriesAccentColor = settings.SeriesAccentColor;
    }
}
