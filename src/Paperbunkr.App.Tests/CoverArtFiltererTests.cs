using Avalonia.Media;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

public class CoverArtFiltererTests
{
    [Fact]
    public void Grayscale_KeepsLuminance_AndDropsColour()
    {
        var (r, g, b) = CoverArtFilterer.Map(255, 0, 0, "grayscale", default);

        Assert.Equal(r, g);
        Assert.Equal(g, b);
        Assert.InRange(r, 74, 77);
    }

    [Fact]
    public void Tint_ScalesTheTintByLuminance()
    {
        var tint = Color.FromRgb(0, 200, 0);
        var white = CoverArtFilterer.Map(255, 255, 255, "tint", tint);
        var black = CoverArtFilterer.Map(0, 0, 0, "tint", tint);

        Assert.Equal((0, 200, 0), ((int)white.R, (int)white.G, (int)white.B));
        Assert.Equal((0, 0, 0), ((int)black.R, (int)black.G, (int)black.B));
    }

    [Fact]
    public void WithNoFilter_TheSameBitmapComesBack()
    {
        Assert.Null(CoverArtFilterer.Filter(null));
    }
}
