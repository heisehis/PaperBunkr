using System;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    internal Func<Bitmap, Task<bool>> BitmapClipboardWriter { get; set; } = ClipboardHelper.TryCopyBitmapAsync;

    public bool IsSpreadShowing => !IsContinuousMode && CurrentPageSecondary is not null;

    internal Bitmap? BuildExportBitmap(bool spread, out string label)
    {
        label = string.Empty;
        if (LoadedIssue is not { FilePath: { Length: > 0 } filePath })
        {
            return null;
        }

        int index = _currentPageIndex;
        bool wantSpread = spread && IsSpreadShowing;
        var first = PageDecodeCore.DecodeSinglePage(filePath, index);
        if (first is null)
        {
            return null;
        }

        if (wantSpread)
        {
            var second = PageDecodeCore.DecodeSinglePage(filePath, index + 1);
            if (second is not null)
            {
                try
                {
                    label = $"Pages {index + 1}-{index + 2}";
                    return SpreadComposer.Compose(first, second, EffectiveReadingMode == ReadingMode.RightToLeft);
                }
                finally
                {
                    first.Dispose();
                    second.Dispose();
                }
            }
        }

        label = $"Page {index + 1}";
        return first;
    }

    private string ExportBaseName(string label) => $"{LoadedIssue?.Series?.Name ?? LoadedIssue?.Title ?? "Comic"} - {label}";

    [RelayCommand]
    private Task CopyPageAsync() => CopyAsync(spread: false);

    [RelayCommand]
    private Task CopySpreadAsync() => CopyAsync(spread: true);

    [RelayCommand]
    private Task CopyWhatYouSeeAsync() => CopyAsync(spread: IsSpreadShowing);

    private async Task CopyAsync(bool spread)
    {
        (Bitmap? bitmap, string label) = await Task.Run(() =>
        {
            var built = BuildExportBitmap(spread, out string builtLabel);
            return (built, builtLabel);
        });

        if (bitmap is null)
        {
            ToastRequested?.Invoke(new ToastRequest("Couldn't copy", "The page could not be read.", ToastSeverity.Error));
            return;
        }

        bool copied = await BitmapClipboardWriter(bitmap);
        if (!copied)
        {
            bitmap.Dispose();
        }

        ToastRequested?.Invoke(copied
            ? new ToastRequest(spread && label.StartsWith("Pages") ? "Spread copied" : "Page copied", label, ToastSeverity.Success)
            : new ToastRequest("Couldn't copy", "The clipboard is not available.", ToastSeverity.Error));
    }

    [RelayCommand]
    private Task SaveSpreadAsPngAsync() => SaveExportAsync(spread: true, PageExportFormat.Png, "png", "PNG Image");

    [RelayCommand]
    private Task SaveSpreadAsJpegAsync() => SaveExportAsync(spread: true, PageExportFormat.Jpeg, "jpg", "JPEG Image");

    private async Task SaveExportAsync(bool spread, PageExportFormat format, string extension, string extensionLabel)
    {
        (Bitmap? bitmap, string label) = await Task.Run(() =>
        {
            var built = BuildExportBitmap(spread, out string builtLabel);
            return (built, builtLabel);
        });

        if (bitmap is null)
        {
            return;
        }

        using (bitmap)
        {
            string? path = await new FilePickerService().PickSaveFileAsync(spread ? "Save Spread As" : "Save Page As", ExportBaseName(label), extension, extensionLabel);
            if (path is null)
            {
                return;
            }

            PageExportService.TryExport(bitmap, path, format);
        }
    }
}
