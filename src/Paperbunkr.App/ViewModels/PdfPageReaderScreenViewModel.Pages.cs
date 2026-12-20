using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.ViewModels;

public partial class PdfPageReaderScreenViewModel
{
    private CancellationTokenSource? _pageThumbnailsCancellation;
    private string? _pdfFilePath;

    [ObservableProperty]
    private bool _isAllPagesOpen;

    public ObservableCollection<PdfPageTile> PageTiles { get; } = new();

    [RelayCommand]
    private void OpenAllPages()
    {
        if (_decoder is null || string.IsNullOrEmpty(_pdfFilePath))
        {
            return;
        }

        ClearPageTiles();
        for (int index = 0; index < PageCount; index++)
        {
            PageTiles.Add(new PdfPageTile(index, index == PageIndex));
        }

        IsAllPagesOpen = true;
        var cancellation = new CancellationTokenSource();
        _pageThumbnailsCancellation = cancellation;
        var tiles = PageTiles.Take(200).ToArray();
        string path = _pdfFilePath;
        _ = Task.Run(() => LoadPageThumbnails(path, tiles, cancellation.Token));
    }

    private static void LoadPageThumbnails(string path, PdfPageTile[] tiles, CancellationToken cancellation)
    {
        try
        {
            using var decoder = ReaderImagePipeline.TryOpen(path);
            if (decoder is null)
            {
                return;
            }

            foreach (var tile in tiles)
            {
                if (cancellation.IsCancellationRequested)
                {
                    return;
                }

                using var stream = new MemoryStream();
                decoder.GetThumbnail(tile.Index).Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                var image = new Bitmap(stream);
                Dispatcher.UIThread.Post(() =>
                {
                    if (cancellation.IsCancellationRequested)
                    {
                        image.Dispose();
                    }
                    else
                    {
                        tile.Image = image;
                    }
                });
            }
        }
        catch (Exception exception)
        {
            Services.DiagnosticsService.LogMilestone($"PDF page thumbnails failed: {exception.GetType().Name}");
        }
    }

    [RelayCommand]
    private void CloseAllPages() => Dispatcher.UIThread.Post(ClearPageTiles);

    [RelayCommand]
    private void OpenPageTile(PdfPageTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        ChangePage(tile.Index - PageIndex);
        Dispatcher.UIThread.Post(ClearPageTiles);
    }

    private void ClearPageTiles()
    {
        _pageThumbnailsCancellation?.Cancel();
        _pageThumbnailsCancellation = null;
        IsAllPagesOpen = false;
        foreach (var tile in PageTiles)
        {
            tile.Image?.Dispose();
        }

        PageTiles.Clear();
    }
}

public sealed partial class PdfPageTile : ObservableObject
{
    public PdfPageTile(int index, bool isCurrent)
    {
        Index = index;
        IsCurrent = isCurrent;
    }

    public int Index { get; }

    public int PageNumber => Index + 1;

    public bool IsCurrent { get; }

    [ObservableProperty]
    private Bitmap? _image;
}
