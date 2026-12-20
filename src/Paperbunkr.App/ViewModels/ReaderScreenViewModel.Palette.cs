using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    private ReaderCommandPaletteViewModel? _palette;

    public ReaderCommandPaletteViewModel Palette => _palette ??= new ReaderCommandPaletteViewModel(BuildPaletteEntries, () => PageCount, GoToPageFromPalette)
    {
        PreviewFor = page => page >= 0 && page < Thumbnails.Count ? Thumbnails[page].CoverImage : null,
    };

    public bool IsKeyboardOverlayOpen => Palette.IsOpen || IsReportPickerOpen || IsAllPagesOpen || IsShortcutListOpen;

    public string CommandPaletteHint => GetShortcutHint(InputActionIds.CommandPalette);

    [RelayCommand]
    private void ToggleCommandPalette() => Palette.Toggle();

    [RelayCommand]
    private void OpenGoToPage()
    {
        if (Palette.IsOpen && Palette.IsGoToPageMode)
        {
            Palette.Close();
            return;
        }

        Palette.OpenGoToPage();
    }

    private void GoToPageFromPalette(int pageIndex)
    {
        if (PageCount <= 0)
        {
            return;
        }

        pageIndex = Math.Clamp(pageIndex, 0, PageCount - 1);
        if (IsContinuousMode)
        {
            ScrollToPageRequested?.Invoke(pageIndex);
        }
        else
        {
            JumpToPage(pageIndex);
        }
    }

    public bool GoToFirstPage()
    {
        if (PageCount <= 0)
        {
            return false;
        }

        GoToPageFromPalette(0);
        return true;
    }

    public bool GoToLastPage()
    {
        if (PageCount <= 0)
        {
            return false;
        }

        GoToPageFromPalette(PageCount - 1);
        return true;
    }

    private static readonly (ReadingMode Mode, string Label)[] PaletteReadingModes =
        ReadingModeCatalog.All.Select(m => (m.Mode, m.Label)).ToArray();

    private static readonly (ImageFitMode Mode, string Label)[] PaletteFitModes =
    [
        (ImageFitMode.Original, "Original size"),
        (ImageFitMode.Fit, "Fit page"),
        (ImageFitMode.FitWidth, "Fit width"),
        (ImageFitMode.FitHeight, "Fit height"),
        (ImageFitMode.BestFit, "Best fit"),
    ];

    internal IReadOnlyList<ReaderPaletteEntry> BuildPaletteEntries()
    {
        var entries = new List<ReaderPaletteEntry>();

        void Add(string title, string group, string? actionId, Action run)
        {
            string? shortcut = actionId is null ? null : Input.ShortcutText(actionId);

            entries.Add(new ReaderPaletteEntry(title, group, shortcut, run));
        }

        Add("Next page", "Navigate", InputActionIds.NextPage, () => NextPageCommand.Execute(null));
        Add("Previous page", "Navigate", InputActionIds.PreviousPage, () => PreviousPageCommand.Execute(null));
        Add("Go to page…", "Navigate", InputActionIds.GoToPage, () => Palette.OpenGoToPage());
        Add("Back to previous position", "Navigate", InputActionIds.JumpBack, () => JumpBackCommand.Execute(null));
        Add("Next chapter", "Navigate", null, () => NextChapterCommand.Execute(null));
        Add("Previous chapter", "Navigate", null, () => PreviousChapterCommand.Execute(null));
        Add("Next bookmark", "Navigate", InputActionIds.NextBookmark, () => NextBookmarkCommand.Execute(null));
        Add("Previous bookmark", "Navigate", InputActionIds.PreviousBookmark, () => PreviousBookmarkCommand.Execute(null));

        Add("Toggle reading direction (left-to-right / right-to-left)", "Reading", null, () => ToggleReadingModeCommand.Execute(null));
        foreach (var (mode, label) in PaletteReadingModes)
        {
            var captured = mode;
            Add($"Reading mode: {label}", "Reading", null, () => SetReadingModeCommand.Execute(captured));
        }

        Add("Guided view (panel by panel)", "Reading", InputActionIds.ToggleGuidedView, () => ToggleGuidedViewCommand.Execute(null));
        Add("Info panel (summary, credits, characters)", "Reading", InputActionIds.ToggleInfoPanel, () => ToggleInfoPanelCommand.Execute(null));
        Add("Note on this page", "Reading", null, () => NoteOnThisPageCommand.Execute(null));
        Add("Clip a region of this page", "Reading", InputActionIds.ClipRegion, () => ToggleClipModeCommand.Execute(null));
        Add("Export notes and clips…", "Reading", null, () => ExportNotesCommand.Execute(null));
        Add("Pin this page as a reference", "Reading", InputActionIds.PinPage, () => PinCurrentPageCommand.Execute(null));
        Add("Unpin the reference page", "Reading", null, () => UnpinPageCommand.Execute(null));
        Add("Pinned page: next size", "Reading", null, () => CyclePinSizeCommand.Execute(null));
        Add("Auto levels", "View", null, () => ToggleAutoLevelsCommand.Execute(null));
        Add("Sharpen: next level (off, 1, 2, 3)", "View", null, () => CycleSharpenCommand.Execute(null));
        Add("Auto-crop margins (this visit)", "View", null, () => ToggleAutoCropCommand.Execute(null));
        Add("Crop this page: follow the setting", "View", null, () => SetCurrentPageCropAutoCommand.Execute(null));
        Add("Crop this page: never", "View", null, () => SetCurrentPageCropNeverCommand.Execute(null));
        Add("Crop this page: always", "View", null, () => SetCurrentPageCropAlwaysCommand.Execute(null));
        Add("Show crop (what auto-crop finds)", "View", null, () => ShowCropCommand.Execute(null));
        Add("Toggle double-page spread", "Reading", null, () => ToggleDoublePageModeCommand.Execute(null));
        foreach (var (mode, label) in PaletteFitModes)
        {
            var captured = mode;
            string? id = mode switch
            {
                ImageFitMode.Original => InputActionIds.FitOriginal,
                ImageFitMode.Fit => InputActionIds.FitAll,
                ImageFitMode.FitWidth => InputActionIds.FitWidth,
                ImageFitMode.FitHeight => InputActionIds.FitHeight,
                _ => InputActionIds.FitBest,
            };
            Add($"Fit: {label}", "Reading", id, () => SetFitModeCommand.Execute(captured));
        }

        Add("Toggle auto-rotate landscape pages", "Reading", null, () => ToggleAutoRotateCommand.Execute(null));
        foreach (var style in Enum.GetValues<PageTransitionStyle>())
        {
            var captured = style;
            Add($"Page transition: {style}", "Reading", null, () => SetPageTransitionStyleCommand.Execute(captured));
        }

        Add("Profile: Standard", "Profile", InputActionIds.NextProfile, () => ApplySessionProfile(ReaderProfileSelector.StandardSessionId, "Standard"));
        foreach (var profile in HasProfiles ? _profileService.List(WorkspaceScreen.Reader) : [])
        {
            var captured = profile;
            Add($"Profile: {profile.Name}", "Profile", null, () => ApplySessionProfile(captured.Id, captured.Name));
        }

        Add("Save current look as a profile…", "Profile", null, () => SaveCurrentAsProfileCommand.Execute(null));
        Add("Use the current profile for this series", "Profile", null, () => UseProfileForSeriesCommand.Execute(null));
        Add("Use the current profile as my default", "Profile", null, () => UseProfileAsDefaultCommand.Execute(null));

        Add("All pages", "View", InputActionIds.AllPages, () => ToggleAllPagesCommand.Execute(null));
        Add("Reading settings", "View", InputActionIds.ReaderSettings, () => ToggleSettingsPanelCommand.Execute(null));
        Add("Keyboard shortcuts", "View", InputActionIds.ShortcutList, () => ToggleShortcutListCommand.Execute(null));
        Add("Toggle fullscreen", "View", InputActionIds.ToggleFullscreen, () => ToggleFullscreenCommand.Execute(null));
        Add("Toggle toolbar", "View", null, () => ToggleChromeCommand.Execute(null));
        Add("Toggle thumbnail rail", "View", null, () => ToggleRailCommand.Execute(null));
        Add("Show tap zones", "View", null, ShowTapZoneFlash);
        Add("Show detected panels", "View", null, () => ShowDetectedPanelsCommand.Execute(null));
        Add("Report bad panel detection (save this page)", "View", null, () => ReportBadPanelsCommand.Execute(null));
        Add("Zoom in", "View", InputActionIds.ZoomIn, () => ZoomInCommand.Execute(null));
        Add("Zoom out", "View", InputActionIds.ZoomOut, () => ZoomOutCommand.Execute(null));
        Add("Zoom: reset to fit (100%)", "View", null, () => ResetZoomCommand.Execute(null));
        Add("Rotate clockwise", "View", InputActionIds.RotateClockwise, () => RotateClockwiseCommand.Execute(null));
        Add("Rotate counter-clockwise", "View", InputActionIds.RotateCounterClockwise, () => RotateCounterClockwiseCommand.Execute(null));
        if (IsContinuousMode)
        {
            Add("Toggle auto-scroll", "View", InputActionIds.ToggleAutoScroll, () => ToggleAutoScrollCommand.Execute(null));
        }

        Add("Rate this issue…", "Page", null, () => EndCardRateCommand.Execute(null));
        Add("Report a bad page…", "Page", InputActionIds.ReportBadPage, () => ReportBadPageCommand.Execute(null));
        Add("Toggle bookmark on this page", "Page", null, () => ToggleBookmarkCommand.Execute(null));
        Add("Copy page", "Page", InputActionIds.CopyPage, () => CopyPageCommand.Execute(null));
        if (IsSpreadShowing)
        {
            Add("Copy spread", "Page", null, () => CopySpreadCommand.Execute(null));
            Add("Save spread as PNG…", "Page", null, () => SaveSpreadAsPngCommand.Execute(null));
            Add("Save spread as JPEG…", "Page", null, () => SaveSpreadAsJpegCommand.Execute(null));
        }

        Add("Save page as PNG…", "Page", null, () => SavePageAsPngCommand.Execute(null));
        Add("Save page as JPEG…", "Page", null, () => SavePageAsJpegCommand.Execute(null));
        Add("Toggle reading stats", "View", InputActionIds.ToggleSessionHud, () => ToggleSessionHudCommand.Execute(null));
        Add("Toggle warm tint", "View", InputActionIds.ToggleWarmShift, () => ToggleWarmShiftCommand.Execute(null));

        Add("Back to the library", "Leave", null, () => GoBackCommand.Execute(null));

        return entries;
    }

    private static readonly TimeSpan TapZoneFlashLifetime = TimeSpan.FromSeconds(3);
    private DispatcherTimer? _tapZoneFlashTimer;

    [ObservableProperty]
    private bool _isTapZoneFlashVisible;

    public TapZoneLayout TapZoneFlashLayout => IsContinuousMode ? ContinuousTapZoneLayout : PagedTapZoneLayout;

    public TapZoneInvert TapZoneFlashInvert => IsContinuousMode ? ContinuousTapZoneInvert : PagedTapZoneInvert;

    public bool TapZoneFlashIsRightToLeft => EffectiveReadingMode is ReadingMode.RightToLeft or ReadingMode.HorizontalContinuousRightToLeft;

    public void ShowTapZoneFlash()
    {
        OnPropertyChanged(nameof(TapZoneFlashLayout));
        OnPropertyChanged(nameof(TapZoneFlashInvert));
        OnPropertyChanged(nameof(TapZoneFlashIsRightToLeft));
        IsTapZoneFlashVisible = true;

        if (_tapZoneFlashTimer is null)
        {
            _tapZoneFlashTimer = new DispatcherTimer { Interval = TapZoneFlashLifetime };
            _tapZoneFlashTimer.Tick += OnTapZoneFlashExpired;
        }

        _tapZoneFlashTimer.Stop();
        _tapZoneFlashTimer.Start();
    }

    internal void OnTapZoneFlashExpired(object? sender, EventArgs e)
    {
        _tapZoneFlashTimer?.Stop();
        IsTapZoneFlashVisible = false;
    }
}
