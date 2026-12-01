using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Paperbunkr.Mobile.Controls;

/// <summary>
/// Shows a thumbnail file. It owns its bitmap: decoded off the UI thread when the control is on screen, disposed when the control
/// leaves the visual tree or shows another file. With a virtualised list that bounds decoded thumbnails to the tiles on screen.
/// </summary>
public sealed class CoverImage : Image
{
    public static readonly StyledProperty<string?> FilePathProperty =
        AvaloniaProperty.Register<CoverImage, string?>(nameof(FilePath));

    private int loadVersion;
    private bool attached;

    public string? FilePath
    {
        get => GetValue(FilePathProperty);
        set => SetValue(FilePathProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FilePathProperty)
            Reload();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        attached = true;
        Reload();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        attached = false;
        loadVersion++;
        Release();
        base.OnDetachedFromVisualTree(e);
    }

    private void Reload()
    {
        int version = ++loadVersion;
        string? path = FilePath;
        Release();
        if (!attached || string.IsNullOrEmpty(path))
            return;
        _ = Task.Run(() =>
        {
            Bitmap? bitmap = null;
            try
            {
                bitmap = new Bitmap(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                // A thumbnail evicted or replaced between listing and loading: show the placeholder.
            }
            Dispatcher.UIThread.Post(() =>
            {
                if (bitmap is null)
                    return;
                if (version != loadVersion || !attached)
                {
                    bitmap.Dispose();
                    return;
                }
                Source = bitmap;
            });
        });
    }

    private void Release()
    {
        var old = Source as IDisposable;
        Source = null;
        old?.Dispose();
    }

    /// <summary>Test seam: whether a bitmap is currently held.</summary>
    internal bool HasBitmap => Source is not null;
}
