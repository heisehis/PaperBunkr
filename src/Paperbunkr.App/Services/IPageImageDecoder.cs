using System;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public interface IPageImageDecoder : IDisposable
{
    int PageCount { get; }

    Bitmap GetPage(int pageIndex);

    Bitmap GetThumbnail(int pageIndex);
}
