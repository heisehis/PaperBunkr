using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine.Scraping;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Scraper;

public static class RemoteCoverImage
{
    public static readonly AttachedProperty<string?> SourceUrlProperty =
        AvaloniaProperty.RegisterAttached<Image, string?>("SourceUrl", typeof(RemoteCoverImage));

    private static readonly AttachedProperty<long> GenerationProperty =
        AvaloniaProperty.RegisterAttached<Image, long>("Generation", typeof(RemoteCoverImage));

    static RemoteCoverImage()
    {
        SourceUrlProperty.Changed.AddClassHandler<Image>(OnSourceUrlChanged);
    }

    public static string? GetSourceUrl(Image image) => image.GetValue(SourceUrlProperty);

    public static void SetSourceUrl(Image image, string? value) => image.SetValue(SourceUrlProperty, value);

    private static void OnSourceUrlChanged(Image image, AvaloniaPropertyChangedEventArgs e)
    {
        long generation = image.GetValue(GenerationProperty) + 1;
        image.SetValue(GenerationProperty, generation);
        image.Source = null;

        string? url = e.NewValue as string;
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        _ = LoadAsync(image, url, generation);
    }

    private static async Task LoadAsync(Image image, string url, long generation)
    {
        Bitmap? bitmap = await RemoteCoverCache.GetAsync(url, CancellationToken.None).ConfigureAwait(true);
        if (image.GetValue(GenerationProperty) != generation)
        {
            return;
        }

        image.Source = bitmap;
    }
}
