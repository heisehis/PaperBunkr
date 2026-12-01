using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader.Panels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    private readonly PagePanelCache _panelCache = new();
    private PagePanelDetectionQueue? _panelDetectionQueue;
    private bool? _configuredGuidedView;

    private PagePanelDetectionQueue PanelDetectionQueue => _panelDetectionQueue ??= new(
        (page, rtl) => PanelAnalyzer(page, rtl),
        ms => Services.Reader.ReaderPerfStats.Current.RecordPanelDetectionMs(ms),
        (key, panels) =>
        {
            if (_loadedIssueId == key.IssueId)
            {
                _panelCache.Set(key.IssueId, key.PageIndex, key.RightToLeft, panels);
            }
        });

    internal Func<Bitmap, bool, PagePanels> PanelAnalyzer { get; set; } = PagePanelAnalyzer.Analyze;

    [ObservableProperty]
    private bool _isGuidedView;

    [ObservableProperty]
    private PagePanels? _currentPagePanels;

    [ObservableProperty]
    private bool _smartDoubleClickZoom = true;

    private bool PanelsRightToLeft => EffectiveReadingMode == ReadingMode.RightToLeft;

    [RelayCommand]
    private void ToggleGuidedView()
    {
        if (IsContinuousMode)
        {
            ToastRequested?.Invoke(new ToastRequest("Guided view is for paged reading"));
            return;
        }

        if (EffectivePageLayoutMode == PageLayoutMode.Double)
        {
            ToastRequested?.Invoke(new ToastRequest("Guided view needs single-page layout", "Turn double-page mode off first."));
            return;
        }

        IsGuidedView = !IsGuidedView;
        if (IsGuidedView)
        {
            ToastRequested?.Invoke(new ToastRequest("Guided view on", "The next key, Space or a click steps through the panels of the page, then on to the next page. G turns it off."));
        }
    }

    partial void OnIsGuidedViewChanged(bool value)
    {
        if (value)
        {
            RequestPanels();
        }
    }

    private void RequestPanels()
    {
        if (!IsGuidedView || CurrentPage is not { } page || _loadedIssueId is not int issueId)
        {
            return;
        }

        int pageIndex = _currentPageIndex;
        bool rtl = PanelsRightToLeft;
        PanelDetectionQueue.SetCurrent(new PagePanelDetectionKey(issueId, pageIndex, rtl));
        if (_panelCache.TryGet(issueId, pageIndex, rtl, out var cached))
        {
            CurrentPagePanels = cached;
            return;
        }

        _ = ResolveAndApplyPanelsAsync(page, issueId, pageIndex, rtl, guidedOnly: true);
    }

    [RelayCommand]
    private async Task EnsurePanelsAsync()
    {
        if (CurrentPagePanels is not null || CurrentPage is not { } page || _loadedIssueId is not int issueId)
        {
            return;
        }

        await ResolveAndApplyPanelsAsync(page, issueId, _currentPageIndex, PanelsRightToLeft, guidedOnly: false);
    }

    private async Task<PagePanels?> ResolvePanelsAsync(Bitmap page, int issueId, int pageIndex, bool rtl, bool keepWhenStale = false)
    {
        if (_panelCache.TryGet(issueId, pageIndex, rtl, out var cached))
        {
            return cached;
        }

        var key = new PagePanelDetectionKey(issueId, pageIndex, rtl);
        PanelDetectionQueue.SetCurrent(CurrentPage is not null && _loadedIssueId is int currentIssue
            ? new PagePanelDetectionKey(currentIssue, _currentPageIndex, PanelsRightToLeft)
            : null);
        var panels = await PanelDetectionQueue.RequestAsync(key, page, keepWhenStale).ConfigureAwait(false);
        return panels;
    }

    private async Task ResolveAndApplyPanelsAsync(Bitmap page, int issueId, int pageIndex, bool rtl, bool guidedOnly)
    {
        var panels = await ResolvePanelsAsync(page, issueId, pageIndex, rtl);
        await UiThread.Switch();
        if (panels is not null && IsSamePanelPage(page, issueId, pageIndex, rtl) && (!guidedOnly || IsGuidedView))
        {
            CurrentPagePanels = panels;
        }
    }

    private bool IsSamePanelPage(Bitmap page, int issueId, int pageIndex, bool rtl) =>
        ReferenceEquals(CurrentPage, page) && _loadedIssueId == issueId && _currentPageIndex == pageIndex && PanelsRightToLeft == rtl;

    private static readonly TimeSpan PanelFlashLifetime = TimeSpan.FromSeconds(3);
    private DispatcherTimer? _panelFlashTimer;

    [ObservableProperty]
    private bool _isPanelFlashVisible;

    [RelayCommand]
    private async Task ShowDetectedPanelsAsync()
    {
        if (IsContinuousMode)
        {
            ToastRequested?.Invoke(new ToastRequest("Panels are detected in paged reading"));
            return;
        }

        if (CurrentPageSecondary is not null)
        {
            ToastRequested?.Invoke(new ToastRequest("Panel detection needs single-page layout"));
            return;
        }

        if (CurrentPage is not { } page || _loadedIssueId is not int issueId)
        {
            return;
        }

        int pageIndex = _currentPageIndex;
        bool rtl = PanelsRightToLeft;
        ToastRequested?.Invoke(new ToastRequest("Finding panels…"));
        var panels = await ResolvePanelsAsync(page, issueId, pageIndex, rtl);
        await UiThread.Switch();
        if (panels is null || !IsSamePanelPage(page, issueId, pageIndex, rtl))
        {
            return;
        }

        CurrentPagePanels = panels;
        IsPanelFlashVisible = true;
        if (_panelFlashTimer is null)
        {
            _panelFlashTimer = new DispatcherTimer { Interval = PanelFlashLifetime };
            _panelFlashTimer.Tick += OnPanelFlashExpired;
        }

        _panelFlashTimer.Stop();
        _panelFlashTimer.Start();
    }

    internal Func<string> PanelReportFolder { get; set; } = () => Path.Combine(Path.GetDirectoryName(PaperbunkrDbContext.GetDefaultDatabasePath()) ?? Path.GetTempPath(), "panel-reports");

    [RelayCommand]
    private async Task ReportBadPanelsAsync()
    {
        if (CurrentPage is not { } page || _loadedIssueId is not int issueId)
        {
            return;
        }

        int pageIndex = _currentPageIndex;
        bool rtl = PanelsRightToLeft;
        Bitmap reportPage;
        try
        {
            reportPage = page.CreateScaledBitmap(page.PixelSize, BitmapInterpolationMode.MediumQuality);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException or InvalidOperationException or ArgumentException)
        {
            ToastRequested?.Invoke(new ToastRequest("Couldn't save the page", ex.Message));
            return;
        }

        ToastRequested?.Invoke(new ToastRequest("Preparing panel report…"));
        try
        {
            var panels = await ResolvePanelsAsync(reportPage, issueId, pageIndex, rtl, keepWhenStale: true) ?? PagePanels.Whole;
            await UiThread.Switch();
            string? folder = null;
            try
            {
                await Task.Run(() =>
                {
                    string destination = Path.Combine(PanelReportFolder(), $"{DateTime.Now:yyyyMMdd-HHmmss}-issue{issueId}-page{pageIndex + 1}");
                    folder = destination;
                    Directory.CreateDirectory(destination);
                    using (var file = File.Create(Path.Combine(destination, "page.png")))
                    {
                        reportPage.Save(file, PngBitmapEncoderOptions.Default);
                    }

                    var json = JsonSerializer.Serialize(new
                    {
                        issueId,
                        pageNumber = pageIndex + 1,
                        rightToLeft = rtl,
                        confident = panels.Confident,
                        modelAvailable = PanelDetectionService.OnnxAvailable,
                        model = new { name = PanelDetectionService.ModelName, sha256 = PanelDetectionService.ModelSha256 },
                        panels = panels.Rects.Select(r => new { r.X, r.Y, r.Width, r.Height }),
                    }, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(Path.Combine(destination, "detection.json"), json);
                });
                await UiThread.Switch();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException or InvalidOperationException or ArgumentException)
            {
                if (folder is not null)
                {
                    try { Directory.Delete(folder, recursive: true); }
                    catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
                }

                ToastRequested?.Invoke(new ToastRequest("Couldn't save the page", ex.Message));
                return;
            }

            ToastRequested?.Invoke(new ToastRequest("Page saved for panel tuning", folder));
        }
        finally
        {
            reportPage.Dispose();
        }
    }

    internal void OnPanelFlashExpired(object? sender, EventArgs e)
    {
        _panelFlashTimer?.Stop();
        IsPanelFlashVisible = false;
    }

    private void ApplyPanelSettings(AppSettings appSettings, AppSettings effective)
    {
        SmartDoubleClickZoom = appSettings.SmartDoubleClickZoom;
        if (_configuredGuidedView != effective.GuidedViewOnOpen)
        {
            _configuredGuidedView = effective.GuidedViewOnOpen;
            IsGuidedView = effective.GuidedViewOnOpen && !IsContinuousMode && EffectivePageLayoutMode != PageLayoutMode.Double;
        }
    }
}
