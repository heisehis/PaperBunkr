using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    private bool _ambientActive;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _ambientMotionEnabled;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _bookLook = true;

    public double BookProgress => PageCount <= 1 ? 0 : Math.Clamp((double)CurrentPageIndex / (PageCount - 1), 0, 1);

    private void SetAmbientActive(bool active)
    {
        _ambientActive = active;
        if (active)
        {
            RefreshAmbientBackdrop();
        }
    }

    internal void RefreshAmbientBackdrop()
    {
        if (!_ambientActive)
        {
            return;
        }

        try
        {
            if (_currentPageIndex < 0 || _currentPageIndex >= Thumbnails.Count)
            {
                return;
            }

            if (Thumbnails[_currentPageIndex].CoverImage is not { } bitmap || EdgesOf(bitmap) is not { } edges)
            {
                return;
            }

            CanvasBackgroundBrush = PageEdgeColors.BuildBrush(edges);
        }
        catch (Exception)
        {
        }
    }

    private static PageEdgeColors.Edges? EdgesOf(Bitmap bitmap)
    {
        int width = bitmap.PixelSize.Width, height = bitmap.PixelSize.Height;
        if (width <= 0 || height <= 0 || (long)width * height > 1_000_000)
        {
            return null;
        }

        var pixels = new uint[width * height];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, width, height), handle.AddrOfPinnedObject(), pixels.Length * 4, width * 4);
        }
        finally
        {
            handle.Free();
        }

        if (bitmap.Format == Avalonia.Platform.PixelFormats.Rgba8888)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                uint p = pixels[i];
                pixels[i] = (p & 0xFF00FF00) | ((p & 0xFF) << 16) | ((p >> 16) & 0xFF);
            }
        }

        return PageEdgeColors.FromPixels(pixels, width, height);
    }
}
