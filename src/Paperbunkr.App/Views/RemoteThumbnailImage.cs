using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Views;

public sealed class RemoteThumbnailImage
{
    private RemoteThumbnailImage()
    {
    }

    public static readonly AttachedProperty<string?> SourceUrlProperty =
        AvaloniaProperty.RegisterAttached<RemoteThumbnailImage, Image, string?>("SourceUrl");
    public static readonly AttachedProperty<string?> LocalPathProperty =
        AvaloniaProperty.RegisterAttached<RemoteThumbnailImage, Image, string?>("LocalPath");

    static RemoteThumbnailImage()
    {
        SourceUrlProperty.Changed.AddClassHandler<Image>(OnSourceUrlChanged);
        LocalPathProperty.Changed.AddClassHandler<Image>((image, e) =>
        {
            image.Source = null;
            if (e.NewValue is string path && System.IO.File.Exists(path))
            {
                try { image.Source = new Avalonia.Media.Imaging.Bitmap(path); } catch (System.IO.IOException) { }
            }
        });
    }

    public static void SetSourceUrl(Image target, string? value) => target.SetValue(SourceUrlProperty, value);

    public static string? GetSourceUrl(Image target) => target.GetValue(SourceUrlProperty);
    public static void SetLocalPath(Image target, string? value) => target.SetValue(LocalPathProperty, value);
    public static string? GetLocalPath(Image target) => target.GetValue(LocalPathProperty);

    private static void OnSourceUrlChanged(Image image, AvaloniaPropertyChangedEventArgs e)
    {
        image.Source = null;
        if (e.NewValue is not string url || string.IsNullOrEmpty(url))
        {
            return;
        }

        _ = LoadAsync(image, url);
    }

    private static async System.Threading.Tasks.Task LoadAsync(Image image, string url)
    {
        var bitmap = await ProviderCoverCandidateCache.FetchAsync(url, System.Threading.CancellationToken.None);
        if (bitmap is null || GetSourceUrl(image) != url)
        {
            return;
        }

        Dispatcher.UIThread.Post(() => image.Source = bitmap);
    }
}
