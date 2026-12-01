using Avalonia;

using Avalonia.Media.Imaging;
using Paperbunkr.App.Views;
using Xunit;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class PageCanvasBitmapLifetimeTests
{
    [Fact]
    public void UnrelatedPropertyChange_AfterPageDisposed_DoesNotAccessBitmap()
    {
        var bitmap = new WriteableBitmap(new PixelSize(100, 200), new Vector(96, 96));
        var canvas = new PageCanvas { Page = bitmap };
        bitmap.Dispose();
        canvas.Tag = "pointer state changed";
    }
}

