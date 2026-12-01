using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.ViewModels;

public partial class BookReaderScreenViewModel
{
    private bool _seedingAids;

    [ObservableProperty]
    private bool _isRulerOn;

    [ObservableProperty]
    private bool _isAutoScrolling;

    [ObservableProperty]
    private int _autoScrollSpeed = BookAutoScrollMath.DefaultSpeed;

    public event Action<int>? RulerMoveRequested;

    public double AutoScrollPixelsPerSecond => BookAutoScrollMath.PixelsPerSecond(AutoScrollSpeed, Settings.LineHeightPixels);

    partial void OnIsAutoScrollingChanged(bool value)
    {
        if (value && IsPaged)
        {
            IsAutoScrolling = false;
        }
    }

    partial void OnIsRulerOnChanged(bool value)
    {
        if (!_seedingAids)
        {
            SaveAidSetting(a => a.BookReaderRulerEnabled = value);
        }
    }

    partial void OnAutoScrollSpeedChanged(int value)
    {
        int clamped = BookAutoScrollMath.ClampSpeed(value);
        if (clamped != value)
        {
            AutoScrollSpeed = clamped;
            return;
        }

        if (!_seedingAids)
        {
            SaveAidSetting(a => a.BookReaderAutoScrollSpeed = clamped);
        }
    }

    private void SaveAidSetting(Action<Paperbunkr.Data.Entities.AppSettings> apply)
    {
        using var context = PaperbunkrDb.CreateContext();
        apply(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    private void SeedAids(Paperbunkr.Data.Entities.AppSettings appSettings)
    {
        _seedingAids = true;
        IsRulerOn = appSettings.BookReaderRulerEnabled;
        AutoScrollSpeed = BookAutoScrollMath.ClampSpeed(appSettings.BookReaderAutoScrollSpeed);
        IsAutoScrolling = false;
        _seedingAids = false;
    }

    [RelayCommand]
    private void ToggleRuler() => IsRulerOn = !IsRulerOn;

    [RelayCommand]
    private void RulerLineUp()
    {
        if (IsRulerOn)
        {
            RulerMoveRequested?.Invoke(-1);
        }
    }

    [RelayCommand]
    private void RulerLineDown()
    {
        if (IsRulerOn)
        {
            RulerMoveRequested?.Invoke(1);
        }
    }

    [RelayCommand]
    private void ToggleAutoScroll()
    {
        if (!IsAutoScrolling && IsPaged)
        {
            return;
        }

        IsAutoScrolling = !IsAutoScrolling;
        _activity.NoteInput();
    }

    [RelayCommand]
    private void AutoScrollFaster()
    {
        AutoScrollSpeed++;
        _activity.NoteInput();
    }

    [RelayCommand]
    private void AutoScrollSlower()
    {
        AutoScrollSpeed--;
        _activity.NoteInput();
    }

    public void OnAutoScrollStoppedByPage() => IsAutoScrolling = false;
}
