using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed partial class ReaderProfileRow : ObservableObject
{
    private readonly Action<ReaderProfileRow>? _select;

    public ReaderProfileRow(int id, string name, bool isBuiltIn, Action<ReaderProfileRow>? select = null)
    {
        Id = id;
        Name = name;
        IsBuiltIn = isBuiltIn;
        _select = select;
    }

    public int Id { get; }

    public string Name { get; }

    public bool IsBuiltIn { get; }

    [ObservableProperty]
    private bool _isActive;

    [RelayCommand]
    private void Select() => _select?.Invoke(this);
}

public partial class ReaderScreenViewModel
{
    private readonly WorkspaceService _profileService = new();

    public event Action<ToastRequest>? ToastRequested;

    public event Action? ProfilesChanged;

    public Action<string?, Action<string>> PromptForName { get; set; } = (_, _) => { };

    public ObservableCollection<ReaderProfileRow> Profiles { get; } = new();

    public string ActiveProfileName => _profile?.Name ?? "Standard";

    public bool CanUpdateActiveProfile => _profile?.Row is { IsBuiltIn: false };

    public bool HasSeriesProfile => _seriesProfileId is not null;

    private int? _seriesProfileId;

    public void RefreshProfiles()
    {
        int activeId = _profile?.Row?.Id ?? ReaderProfileSelector.StandardSessionId;
        Profiles.Clear();
        Profiles.Add(new ReaderProfileRow(ReaderProfileSelector.StandardSessionId, "Standard", isBuiltIn: true, SelectProfile));
        foreach (var row in _profileService.List(WorkspaceScreen.Reader))
        {
            Profiles.Add(new ReaderProfileRow(row.Id, row.Name, row.IsBuiltIn, SelectProfile));
        }

        foreach (var row in Profiles)
        {
            row.IsActive = row.Id == activeId;
        }
    }

    private void NotifyProfileChanged()
    {
        OnPropertyChanged(nameof(ActiveProfileName));
        OnPropertyChanged(nameof(CanUpdateActiveProfile));
        int activeId = _profile?.Row?.Id ?? ReaderProfileSelector.StandardSessionId;
        foreach (var row in Profiles)
        {
            row.IsActive = row.Id == activeId;
        }
    }

    private void SelectProfile(ReaderProfileRow row) => ApplySessionProfile(row.Id, row.Name);

    public void ApplySessionProfile(int profileId, string name)
    {
        var before = (PagedTapZoneLayout, PagedTapZoneInvert, ContinuousTapZoneLayout, ContinuousTapZoneInvert);
        _sessionProfileId = profileId;
        ClearVisitOverrides();
        ReapplyProfile();
        RefreshBackgroundSwatches();
        ToastRequested?.Invoke(new ToastRequest($"Profile: {(profileId == ReaderProfileSelector.StandardSessionId ? "Standard" : name)}"));

        if (before != (PagedTapZoneLayout, PagedTapZoneInvert, ContinuousTapZoneLayout, ContinuousTapZoneInvert))
        {
            ShowTapZoneFlash();
        }
    }

    private void ReapplyProfile()
    {
        if (_loadedIssueId is not int issueId || _loadedSeriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        var series = context.Series.Find(seriesId);
        if (issue is null || series is null)
        {
            return;
        }

        var settings = context.GetOrCreateAppSettings();
        _profile = ReaderProfileSelector.Resolve(context, series, settings, _sessionProfileId);
        var effective = _profile.Effective;

        _autoHideChromeEnabled = ApplyVisitOverrides(effective).ReaderAutoHideChrome;
        ChromeHoverMode = effective.ReaderChromeHoverMode;
        FitMode = ReaderProfileResolution.FitMode(_profile.SessionState, issue, series, effective);
        AutoRotate = ReaderProfileResolution.AutoRotate(_profile.SessionState, issue, series, effective);
        ApplyAdjustmentDefaults(issue, effective);
        ApplyImageQualityDefaults(issue, effective, pushIfChanged: true);
        RefreshDisplaySettings();
    }

    private void ApplyAdjustmentDefaults(Issue issue, AppSettings effective)
    {
        var session = _profile?.SessionState;
        var brightness = ReaderProfileResolution.Adjust(session?.Brightness, issue.BrightnessOverride, effective.DefaultBrightness);
        var contrast = ReaderProfileResolution.Adjust(session?.Contrast, issue.ContrastOverride, effective.DefaultContrast);
        var saturation = ReaderProfileResolution.Adjust(session?.Saturation, issue.SaturationOverride, effective.DefaultSaturation);
        var gamma = ReaderProfileResolution.Adjust(session?.Gamma, issue.GammaOverride, effective.DefaultGamma);

        _brightnessGlobalDefault = brightness.GlobalDefault;
        _contrastGlobalDefault = contrast.GlobalDefault;
        _saturationGlobalDefault = saturation.GlobalDefault;
        _gammaGlobalDefault = gamma.GlobalDefault;
        _suppressAdjustmentPersist = true;
        Brightness = brightness.Value;
        Contrast = contrast.Value;
        Saturation = saturation.Value;
        Gamma = gamma.Value;
        _suppressAdjustmentPersist = false;
    }

    private void ClearSessionProfile()
    {
        _sessionProfileId = null;
        ClearVisitOverrides();
        ClearImageQualitySession();
    }

    [RelayCommand]
    private void NextProfile()
    {
        var rows = new List<(int Id, string Name)> { (ReaderProfileSelector.StandardSessionId, "Standard") };
        rows.AddRange(_profileService.List(WorkspaceScreen.Reader).Select(r => (r.Id, r.Name)));
        int currentId = _sessionProfileId ?? _profile?.Row?.Id ?? ReaderProfileSelector.StandardSessionId;
        int index = rows.FindIndex(r => r.Id == currentId);
        var next = rows[(index + 1) % rows.Count];
        ApplySessionProfile(next.Id, next.Name);
    }

    internal ReaderProfileState? CaptureProfileState()
    {
        if (_profile is not { } profile)
        {
            return null;
        }

        var e = ApplyVisitOverrides(profile.Effective);
        return new ReaderProfileState(
            FitMode: FitMode,
            AutoRotate: AutoRotate,
            PageLayoutMode: EffectivePageLayoutMode,
            PageTransitionStyle: PageTransitionStyle,
            PageTransitionDurationMs: PageTransitionDurationMs,
            Brightness: Brightness,
            Contrast: Contrast,
            Saturation: Saturation,
            Gamma: Gamma,
            ImageBackgroundMode: e.ImageBackgroundMode,
            BackgroundColor: e.BackgroundColor,
            BackgroundTexture: e.BackgroundTexture,
            PageMarginEnabled: e.PageMarginEnabled,
            PageMarginPercentWidth: e.PageMarginPercentWidth,
            ReaderAutoHideChrome: e.ReaderAutoHideChrome,
            ReaderBookLook: e.ReaderBookLook,
            ReaderChromeHoverMode: e.ReaderChromeHoverMode,
            PagedTapZoneLayout: PagedTapZoneLayout,
            PagedTapZoneInvert: PagedTapZoneInvert,
            ContinuousTapZoneLayout: ContinuousTapZoneLayout,
            ContinuousTapZoneInvert: ContinuousTapZoneInvert,
            AutoLevels: AutoLevels,
            Sharpen: Sharpen,
            AutoCrop: AutoCrop,
            PageFrameStyle: e.ReaderPageFrameStyle);
    }

    [RelayCommand]
    private void SaveCurrentAsProfile() => PromptForName(null, SaveCurrentAsProfileNamed);

    internal void SaveCurrentAsProfileNamed(string name)
    {
        if (CaptureProfileState() is not { } state || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        string json = ReaderProfileStateJson.Serialize(state);
        var existing = _profileService.List(WorkspaceScreen.Reader)
            .FirstOrDefault(w => !w.IsBuiltIn && string.Equals(w.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        int id;
        if (existing is not null)
        {
            _profileService.UpdateState(existing.Id, json);
            id = existing.Id;
        }
        else
        {
            id = _profileService.Create(WorkspaceScreen.Reader, name.Trim(), json).Id;
        }

        RefreshProfiles();
        ProfilesChanged?.Invoke();
        ApplySessionProfile(id, name.Trim());
    }

    [RelayCommand]
    private void UpdateActiveProfile()
    {
        if (_profile?.Row is not { IsBuiltIn: false } row || CaptureProfileState() is not { } state)
        {
            return;
        }

        _profileService.UpdateState(row.Id, ReaderProfileStateJson.Serialize(state));
        ToastRequested?.Invoke(new ToastRequest($"Updated profile “{row.Name}”"));
    }

    [RelayCommand]
    private void UseProfileForSeries()
    {
        if (_loadedSeriesId is not int seriesId)
        {
            return;
        }

        int? profileId = _profile?.Row?.Id;
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        if (context.Series.Find(seriesId) is not { } series)
        {
            return;
        }

        series.ReaderProfileId = profileId;
        context.SaveChanges();
        _seriesProfileId = profileId;
        OnPropertyChanged(nameof(HasSeriesProfile));
        ToastRequested?.Invoke(new ToastRequest(profileId is null ? $"“{series.Name}” uses your standard settings" : $"“{series.Name}” opens with {ActiveProfileName}"));
    }

    [RelayCommand]
    private void ClearSeriesProfile()
    {
        if (_loadedSeriesId is not int seriesId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        if (context.Series.Find(seriesId) is { } series)
        {
            series.ReaderProfileId = null;
            context.SaveChanges();
        }

        _seriesProfileId = null;
        OnPropertyChanged(nameof(HasSeriesProfile));
    }

    [RelayCommand]
    private void UseProfileAsDefault()
    {
        int? profileId = _profile?.Row?.Id;
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        context.GetOrCreateAppSettings().DefaultReaderProfileId = profileId;
        context.SaveChanges();
        ToastRequested?.Invoke(new ToastRequest(profileId is null ? "Your standard settings are the default" : $"{ActiveProfileName} is now your default profile"));
    }
}
