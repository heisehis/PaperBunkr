using System;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPin), nameof(IsPinShown))]
    private Bitmap? _pinnedImage;

    [ObservableProperty]
    private string? _pinnedCaption;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinWidth))]
    private PinSize _pinSize = PinSize.Medium;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinHorizontalAlignment), nameof(PinVerticalAlignment), nameof(PinMargin))]
    private PinCorner _pinCorner = PinCorner.TopRight;

    public bool HasPin => PinnedImage is not null;

    public bool IsPinShown => HasPin && !Info.IsOpen;

    public double PinWidth => ReaderPinMath.WidthFor(PinSize);

    public HorizontalAlignment PinHorizontalAlignment => PinCorner is PinCorner.TopLeft or PinCorner.BottomLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;

    public VerticalAlignment PinVerticalAlignment => PinCorner is PinCorner.TopLeft or PinCorner.TopRight ? VerticalAlignment.Top : VerticalAlignment.Bottom;

    public Thickness PinMargin => ReaderPinMath.MarginFor(PinCorner);

    private void HookPinToInfoPanel() => Info.PropertyChanged += (_, e) =>
    {
        if (e.PropertyName == nameof(ReaderInfoPanelViewModel.IsOpen))
        {
            OnPropertyChanged(nameof(IsPinShown));
        }
    };

    [RelayCommand]
    private void PinCurrentPage()
    {
        if (_decoder is null || _loadedIssueId is null)
        {
            return;
        }

        try
        {
            var source = _decoder.GetPage(_currentPageIndex);
            var size = ReaderPinMath.CopySize(source.PixelSize);
            PinnedImage = source.CreateScaledBitmap(size, BitmapInterpolationMode.HighQuality);
            string series = Info.Model?.SeriesLine ?? "Page";
            PinnedCaption = $"{series} · page {_currentPageIndex + 1}";
            ToastRequested?.Invoke(new ToastRequest("Page pinned", "It stays in the corner while you read. Click its X to unpin."));
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or ArgumentException)
        {
            ToastRequested?.Invoke(new ToastRequest("Couldn't pin this page", "The page isn't ready yet - try again in a moment.", ToastSeverity.Warning));
        }
    }

    [RelayCommand]
    private void UnpinPage()
    {
        PinnedImage = null;
        PinnedCaption = null;
    }

    [RelayCommand]
    private void CyclePinSize() => PinSize = ReaderPinMath.Next(PinSize);

    internal void SetPinCorner(PinCorner corner) => PinCorner = corner;

    internal void StepPinSize(bool up) => PinSize = ReaderPinMath.Step(PinSize, up);

    private void ClearPin()
    {
        PinnedImage = null;
        PinnedCaption = null;
    }
}
