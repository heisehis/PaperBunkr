using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    public static class AppearanceTabKeys
    {
        public const string Theme = "theme";
        public const string Personalize = "personalize";
        public const string Covers = "covers";
        public const string Interface = "interface";
    }

    public SettingsTabs AppearanceTabs { get; } = new(new SettingsTabItem[]
    {
        new(AppearanceTabKeys.Theme, "Theme"),
        new(AppearanceTabKeys.Personalize, "Personalize"),
        new(AppearanceTabKeys.Covers, "Covers & Detail"),
        new(AppearanceTabKeys.Interface, "Home & Interface"),
    });

    public const string InstalledGallerySegment = "Installed";

    private static readonly string[] GallerySegmentOrder = { "Dark", "Light", "Accessibility", InstalledGallerySegment };

    public ObservableCollection<ThemeGallerySegment> ThemeGallerySegments { get; } = new(GallerySegmentOrder.Select(k => new ThemeGallerySegment(k, k)));

    public ObservableCollection<ThemeSummary> VisibleThemes { get; } = new();

    public string SelectedGallerySegment { get; private set; } = "Dark";

    private bool _gallerySegmentChosen;

    [RelayCommand]
    private void SelectGallerySegment(string? key)
    {
        if (key is null || !GallerySegmentOrder.Contains(key, StringComparer.Ordinal))
        {
            return;
        }

        _gallerySegmentChosen = true;
        SetGallerySegment(key);
    }

    private void SetGallerySegment(string key)
    {
        SelectedGallerySegment = key;
        OnPropertyChanged(nameof(SelectedGallerySegment));
        foreach (var segment in ThemeGallerySegments)
        {
            segment.IsSelected = string.Equals(segment.Key, key, StringComparison.Ordinal);
        }

        SyncVisibleThemes();
    }

    private static bool InGallerySegment(ThemeSummary theme, string key) => string.Equals(key, InstalledGallerySegment, StringComparison.Ordinal)
        ? theme.IsInstalled
        : string.Equals(theme.Group, key, StringComparison.Ordinal);

    private void SyncVisibleThemes()
    {
        var shown = Themes.Where(t => !t.IsGalleryHidden).ToList();
        foreach (var segment in ThemeGallerySegments)
        {
            segment.Count = shown.Count(t => InGallerySegment(t, segment.Key));
        }

        SyncCollection(VisibleThemes, shown.Where(t => InGallerySegment(t, SelectedGallerySegment)).OrderBy(t => t.IsInstalled).ToList());
    }

    internal static void SyncCollection<T>(ObservableCollection<T> target, IReadOnlyList<T> desired) where T : class
    {
        for (int i = target.Count - 1; i >= 0; i--)
        {
            if (!desired.Any(d => ReferenceEquals(d, target[i])))
            {
                target.RemoveAt(i);
            }
        }

        for (int i = 0; i < desired.Count; i++)
        {
            if (i < target.Count && ReferenceEquals(target[i], desired[i]))
            {
                continue;
            }

            int existing = -1;
            for (int j = i + 1; j < target.Count; j++)
            {
                if (ReferenceEquals(target[j], desired[i]))
                {
                    existing = j;
                    break;
                }
            }

            if (existing >= 0)
            {
                target.Move(existing, i);
            }
            else
            {
                target.Insert(i, desired[i]);
            }
        }
    }

    public ThemeSummary? ActiveThemeSummary { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLibraryThemePreview), nameof(ShowReaderThemePreview), nameof(ShowBookshelfThemePreview))]
    private string _activeThemePreviewTab = "Library";

    public bool ShowLibraryThemePreview => ActiveThemePreviewTab == "Library";
    public bool ShowReaderThemePreview => ActiveThemePreviewTab == "Reader";
    public bool ShowBookshelfThemePreview => ActiveThemePreviewTab == "Bookshelf";

    [RelayCommand]
    private void SelectThemePreviewTab(string? tab)
    {
        if (tab is "Library" or "Reader" or "Bookshelf") ActiveThemePreviewTab = tab;
    }

    public ObservableCollection<GlowTierSample> GlowTierSamples { get; } = new();

    public ObservableCollection<DensitySample> DensitySamples { get; } = new();

    private ThemeCustomizationViewModel? _themeCustomization;

    public ThemeCustomizationViewModel ThemeCustomization => _themeCustomization ??= new ThemeCustomizationViewModel(
        _themeService,
        () => string.IsNullOrWhiteSpace(AccentOverrideHexText) ? null : AccentOverrideHexText,
        value => AccentOverrideHexText = value ?? string.Empty);

    private PersonalizeViewModel? _personalize;

    public PersonalizeViewModel Personalize => _personalize ??= new PersonalizeViewModel(
        _themeService,
        () => string.IsNullOrWhiteSpace(AccentOverrideHexText) ? null : AccentOverrideHexText,
        value => AccentOverrideHexText = value ?? string.Empty,
        FontFamilies,
        links: new PersonalizeLinks(
            () => SelectedFontFamily,
            font => SelectedFontFamily = font,
            () => GlowTierText,
            tier => GlowTierText = tier,
            GlowTierOptionsList,
            GlowTierSamples,
            () =>
            {
                _suppressThemeOptionsApply = true;
                GlowTierText = GlowTierToText(_themeService.GetGlowTier());
                _suppressThemeOptionsApply = false;
            },
            ExportThemeCustomizationsCommand,
            ImportThemeCustomizationsCommand));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasThemeFileMessage))]
    private string _themeFileMessage = string.Empty;

    public bool HasThemeFileMessage => !string.IsNullOrEmpty(ThemeFileMessage);

    public ObservableCollection<string> InstallNotes { get; } = new();

    public bool HasInstallNotes => InstallNotes.Count > 0;

    private void RefreshInstallNotes()
    {
        InstallNotes.Clear();
        if (_themeService.LastInstallResult is { } result)
        {
            foreach (var finding in result.Diagnostics.Where(d => d.Severity != Theming.ThemeDiagnosticSeverity.Information))
            {
                InstallNotes.Add(string.IsNullOrEmpty(finding.PropertyPath) ? finding.Message : $"{finding.PropertyPath}: {finding.Message}");
            }
        }

        OnPropertyChanged(nameof(HasInstallNotes));
    }

    [RelayCommand]
    private async Task ExportActiveTheme()
    {
        if (ActiveThemeSummary is not { } active)
        {
            return;
        }

        string? path = await _filePicker.PickSaveFileAsync("Export Theme", active.FamilyKey + ".crpck", "crpck", "Paperbunkr Theme");
        if (path is null)
        {
            return;
        }

        ThemeFileMessage = _themeService.ExportThemePackage(active.Key, path, out string? error)
            ? $"Exported {active.FamilyName}."
            : error ?? "The theme could not be exported.";
    }

    [RelayCommand]
    private async Task ExportThemeCustomizations()
    {
        string? path = await _filePicker.PickSaveFileAsync("Export My Look", "paperbunkr-look.json", "json", "Paperbunkr look");
        if (path is null)
        {
            return;
        }

        ThemeFileMessage = _themeService.ExportCustomizations(path, out string? error) ? "Exported your look." : error ?? "Your look could not be exported.";
    }

    [RelayCommand]
    private async Task ImportThemeCustomizations()
    {
        string? path = await _filePicker.PickOpenFileAsync("Import a Look", "json", "Paperbunkr look");
        if (path is null)
        {
            return;
        }

        if (_themeService.ImportCustomizations(path, out string? error, out string? note))
        {
            ThemeFileMessage = note is null ? "Imported your look." : "Imported your look. " + note;
            ReloadLookMirrors();
            RefreshThemes();
        }
        else
        {
            ThemeFileMessage = error ?? "That file could not be imported.";
        }
    }


    private void ReloadLookMirrors()
    {
        _suppressThemeOptionsApply = true;
        AccentOverrideHexText = _themeService.GetAccentOverrideHex() ?? string.Empty;
        GlowTierText = GlowTierToText(_themeService.GetGlowTier());
        _suppressThemeOptionsApply = false;

        _suppressFontApply = true;
        SelectedFontFamily = _themeService.GetSelectedFontFamily() ?? "System Default";
        _suppressFontApply = false;

        _themeCustomization?.Refresh();
        _personalize?.Refresh();
    }

    partial void OnThemeFileMessageChanged(string value)
    {
        if (_personalize is not null)
        {
            _personalize.LookFileMessage = value;
        }
    }

    public ObservableCollection<ThemeSummary> ActiveFamilyVariants { get; } = new();

    public bool HasActiveFamilyVariants => ActiveFamilyVariants.Count > 1;

    private void RefreshThemeGallery()
    {
        ActiveThemeSummary = Themes.FirstOrDefault(t => t.IsActive);
        OnPropertyChanged(nameof(ActiveThemeSummary));

        if (_gallerySegmentChosen)
        {
            SyncVisibleThemes();
        }
        else
        {
            SetGallerySegment(ActiveThemeSummary?.Group ?? "Dark");
        }

        var variants = ActiveThemeSummary is { HasVariants: true } active
            ? Themes.Where(t => string.Equals(t.FamilyKey, active.FamilyKey, StringComparison.OrdinalIgnoreCase) && !t.IsGalleryHidden).ToList()
            : new List<ThemeSummary>();
        SyncCollection(ActiveFamilyVariants, variants);

        OnPropertyChanged(nameof(HasActiveFamilyVariants));
        _themeCustomization?.Refresh();
        RefreshAppearanceSamples();
    }

    private void RefreshAppearanceSamples()
    {
        var glow = ResolveGlowColor();
        if (GlowTierSamples.Count == 0)
        {
            string[] labels = { "Off", "Subtle", "Normal", "Vivid" };
            for (int tier = ThemeService.GlowTierOff; tier <= ThemeService.GlowTierVivid; tier++)
            {
                GlowTierSamples.Add(new GlowTierSample(tier, labels[tier], ThemeService.BuildGlowRing(glow, tier)));
            }
        }
        else
        {
            foreach (var sample in GlowTierSamples)
            {
                sample.Shadow = ThemeService.BuildGlowRing(glow, sample.Tier);
            }
        }

        int activeTier = GlowTierFromText(GlowTierText);
        foreach (var sample in GlowTierSamples)
        {
            sample.IsActive = sample.Tier == activeTier;
        }

        if (DensitySamples.Count == 0)
        {
            for (int preset = DensityPresets.Compact; preset <= DensityPresets.Spacious; preset++)
            {
                var real = DensityPresets.For(preset).ListRowPadding;
                DensitySamples.Add(new DensitySample(preset, DensityPresets.NameOf(preset), new Thickness(0, real.Top * 0.6, 0, real.Bottom * 0.6)));
            }
        }

        int activePreset = DensityPresets.FromName(DensityText);
        foreach (var sample in DensitySamples)
        {
            sample.IsActive = sample.Preset == activePreset;
        }
    }

    private static Color ResolveGlowColor()
    {
        var resources = Application.Current?.Resources;
        if (resources is not null)
        {
            foreach (string key in new[] { "PbGlowColor", "PbAccentColor" })
            {
                if (resources.TryGetResource(key, null, out var value) && value is Color color)
                {
                    return color;
                }
            }
        }

        return Color.Parse("#99E0995A");
    }
}
