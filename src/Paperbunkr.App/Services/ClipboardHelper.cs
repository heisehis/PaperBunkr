using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public static class ClipboardHelper
{
    private static Bitmap? _lastCopiedBitmap;

    public static async Task CopyTextAsync(string text)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow.Clipboard: { } clipboard })
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public static async Task<bool> TryCopyBitmapAsync(Bitmap bitmap)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow.Clipboard: { } clipboard })
        {
            return false;
        }

        try
        {
            await clipboard.SetBitmapAsync(bitmap);
        }
        catch (Exception)
        {
            return false;
        }

        var previous = _lastCopiedBitmap;
        _lastCopiedBitmap = bitmap;
        previous?.Dispose();
        return true;
    }
}
