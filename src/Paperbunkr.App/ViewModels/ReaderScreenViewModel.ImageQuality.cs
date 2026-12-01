using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    [ObservableProperty]
    private bool _autoLevels;

    [ObservableProperty]
    private int _sharpen;

    [ObservableProperty]
    private int _imageProcessingVersion;

    private bool _autoLevelsGlobalDefault;
    private int _sharpenGlobalDefault;
    private bool _autoCropSetting;
    private bool? _autoCropSession;
    private bool _suppressImageQualityPersist;
    private Dictionary<int, PageCropMode> _cropOverrides = new();

    public bool AutoCrop => _autoCropSession ?? _autoCropSetting;

    public PageCropMode CurrentPageCropMode => _cropOverrides.TryGetValue(_currentPageIndex, out var mode) ? mode : PageCropMode.Auto;

    partial void OnAutoLevelsChanged(bool value)
    {
        if (_suppressImageQualityPersist)
        {
            return;
        }

        PersistImageQuality(issue => issue.AutoLevelsOverride = value == _autoLevelsGlobalDefault ? null : value);
        PushImageProcessing(refresh: true);
    }

    partial void OnSharpenChanged(int value)
    {
        if (_suppressImageQualityPersist)
        {
            return;
        }

        int clamped = Math.Clamp(value, 0, ImageAdjustmentMath.MaxSharpen);
        if (clamped != value)
        {
            Sharpen = clamped;
            return;
        }

        PersistImageQuality(issue => issue.SharpenOverride = value == _sharpenGlobalDefault ? null : value);
    }

    private void PersistImageQuality(Action<Issue> apply)
    {
        if (_suppressImageQualityPersist || _loadedIssueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        var issue = context.Issues.Find(issueId);
        if (issue is not null)
        {
            apply(issue);
            context.SaveChanges();
        }
    }

    private void ApplyImageQualityDefaults(Issue? issue, AppSettings effective, bool pushIfChanged)
    {
        bool levelsBefore = AutoLevels;
        bool cropBefore = AutoCrop;
        _autoLevelsGlobalDefault = effective.DefaultAutoLevels;
        _sharpenGlobalDefault = Math.Clamp(effective.DefaultSharpen, 0, ImageAdjustmentMath.MaxSharpen);
        _autoCropSetting = effective.AutoCropMargins;

        _suppressImageQualityPersist = true;
        AutoLevels = issue?.AutoLevelsOverride ?? _autoLevelsGlobalDefault;
        Sharpen = Math.Clamp(issue?.SharpenOverride ?? _sharpenGlobalDefault, 0, ImageAdjustmentMath.MaxSharpen);
        _suppressImageQualityPersist = false;
        OnPropertyChanged(nameof(AutoCrop));

        if (pushIfChanged && (AutoLevels != levelsBefore || AutoCrop != cropBefore))
        {
            PushImageProcessing(refresh: true);
        }
    }

    private void PushImageProcessing(bool refresh)
    {
        if (_decoder is not IReaderPageProcessing processing)
        {
            return;
        }

        processing.SetProcessing(new PageProcessingOptions(AutoLevels, AutoCrop), _cropOverrides);
        if (!refresh)
        {
            return;
        }

        ImageProcessingVersion++;
        if (!IsContinuousMode)
        {
            RefreshCurrentPage();
        }
    }

    private void LoadCropOverrides(PaperbunkrDbContext context, int issueId) =>
        _cropOverrides = context.PageCropOverrides.Where(o => o.IssueId == issueId).ToDictionary(o => o.PageNumber, o => o.Mode);

    private void ClearImageQualitySession() => _autoCropSession = null;

    private void ResetImageQuality(Issue? issue)
    {
        _suppressImageQualityPersist = true;
        bool levelsChanged = AutoLevels != _autoLevelsGlobalDefault;
        AutoLevels = _autoLevelsGlobalDefault;
        Sharpen = _sharpenGlobalDefault;
        _suppressImageQualityPersist = false;
        if (issue is not null)
        {
            issue.AutoLevelsOverride = null;
            issue.SharpenOverride = null;
        }

        if (levelsChanged)
        {
            PushImageProcessing(refresh: true);
        }
    }

    [RelayCommand]
    private void ToggleAutoLevels() => AutoLevels = !AutoLevels;

    [RelayCommand]
    private void CycleSharpen() => Sharpen = (Sharpen + 1) % (ImageAdjustmentMath.MaxSharpen + 1);

    [RelayCommand]
    private void ToggleAutoCrop()
    {
        _autoCropSession = !AutoCrop;
        OnPropertyChanged(nameof(AutoCrop));
        PushImageProcessing(refresh: true);
        ToastRequested?.Invoke(new ToastRequest(AutoCrop ? "Auto-crop on" : "Auto-crop off", "For this visit only. The setting is in Preferences → Reader."));
    }

    [RelayCommand]
    private void SetCurrentPageCropAuto() => SetPageCropMode(_currentPageIndex, PageCropMode.Auto);

    [RelayCommand]
    private void SetCurrentPageCropNever() => SetPageCropMode(_currentPageIndex, PageCropMode.Never);

    [RelayCommand]
    private void SetCurrentPageCropAlways() => SetPageCropMode(_currentPageIndex, PageCropMode.Always);

    internal void SetPageCropMode(int pageIndex, PageCropMode mode)
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var row = context.PageCropOverrides.FirstOrDefault(o => o.IssueId == issueId && o.PageNumber == pageIndex);
            if (mode == PageCropMode.Auto)
            {
                if (row is not null)
                {
                    context.PageCropOverrides.Remove(row);
                }
            }
            else if (row is null)
            {
                context.PageCropOverrides.Add(new PageCropOverride { IssueId = issueId, PageNumber = pageIndex, Mode = mode });
            }
            else
            {
                row.Mode = mode;
            }

            context.SaveChanges();
        }

        if (mode == PageCropMode.Auto)
        {
            _cropOverrides.Remove(pageIndex);
        }
        else
        {
            _cropOverrides[pageIndex] = mode;
        }

        OnPropertyChanged(nameof(CurrentPageCropMode));
        PushImageProcessing(refresh: true);
        ToastRequested?.Invoke(new ToastRequest(
            mode switch
            {
                PageCropMode.Never => "This page is never cropped",
                PageCropMode.Always => "This page is always cropped",
                _ => "This page follows the auto-crop setting",
            }));
    }

    [RelayCommand]
    private void ShowCrop()
    {
        if (_decoder is not IReaderPageProcessing processing)
        {
            return;
        }

        var crop = processing.DetectCrop(_currentPageIndex);
        ToastRequested?.Invoke(crop is { } c
            ? new ToastRequest("Auto-crop would trim", $"Left {c.Left:P0}, top {c.Top:P0}, right {c.Right:P0}, bottom {c.Bottom:P0} of this page.")
            : new ToastRequest("Nothing to trim", "No plain scan border found on this page."));
    }
}
