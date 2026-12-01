using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Paperbunkr.App.Services;
using SkiaSharp;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class CoverWallRendererTests
{
    private static Bitmap SolidCover(int w, int h) =>
        new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

    [Fact]
    public void Render_ReturnsBitmapOfRequestedSize_ForAHandfulOfCovers()
    {
        var covers = new List<Bitmap> { SolidCover(60, 90), SolidCover(80, 120), SolidCover(64, 96), SolidCover(70, 100) };

        var wall = CoverWallRenderer.Render(covers, new PixelSize(800, 240));

        Assert.NotNull(wall);
        Assert.Equal(new PixelSize(800, 240), wall!.PixelSize);
    }

    [Fact]
    public void Render_ReturnsNull_WhenThereAreNoCovers()
    {
        Assert.Null(CoverWallRenderer.Render(new List<Bitmap>(), new PixelSize(800, 240)));
    }

    [Fact]
    public void Render_HandlesFewerCoversThanTheGridWouldLike()
    {
        var covers = new List<Bitmap> { SolidCover(60, 90) };

        var wall = CoverWallRenderer.Render(covers, new PixelSize(400, 200));

        Assert.NotNull(wall);
        Assert.Equal(new PixelSize(400, 200), wall!.PixelSize);
    }

    [Fact]
    public void Render_ReturnsNull_ForANonPositiveTargetSize()
    {
        var covers = new List<Bitmap> { SolidCover(60, 90) };

        Assert.Null(CoverWallRenderer.Render(covers, new PixelSize(0, 240)));
    }

    [Fact]
    public void Render_WithWindows11BaseColor_IsVisiblyLighterThan_TheOldHardcodedDefault()
    {
        var covers = new List<Bitmap> { SolidCover(60, 90), SolidCover(80, 120) };
        var windows11Surface0 = Color.Parse("#F3F3F3");
        var lightBaseColor = new SKColor(windows11Surface0.R, windows11Surface0.G, windows11Surface0.B);

        var oldStyleRender = CoverWallRenderer.Render(covers, new PixelSize(400, 200), CoverWallRenderer.DefaultBaseColor);
        var themedRender = CoverWallRenderer.Render(covers, new PixelSize(400, 200), lightBaseColor);

        Assert.NotNull(oldStyleRender);
        Assert.NotNull(themedRender);

        double oldLuminance = CornerLuminance(oldStyleRender!);
        double themedLuminance = CornerLuminance(themedRender!);

        Assert.True(themedLuminance > oldLuminance + 20,
            $"windows_11-themed corner (luminance {themedLuminance}) should be visibly lighter than the old hardcoded-default corner (luminance {oldLuminance})");
    }

    [Theory]
    [InlineData("#0A0B0D")]
    [InlineData("#060810")]
    [InlineData("#000000")]
    [InlineData("#F3F3F3")]
    public void Render_CornerLuminance_TracksTheGivenBaseColorsLuminance(string skinSurface0Hex)
    {
        var covers = new List<Bitmap> { SolidCover(60, 90), SolidCover(80, 120) };
        var skinColor = Color.Parse(skinSurface0Hex);
        var baseColor = new SKColor(skinColor.R, skinColor.G, skinColor.B);

        var wall = CoverWallRenderer.Render(covers, new PixelSize(400, 200), baseColor);
        Assert.NotNull(wall);

        double cornerLuminance = CornerLuminance(wall!);
        double skinLuminance = Luminance(skinColor.R, skinColor.G, skinColor.B);

        Assert.InRange(cornerLuminance, skinLuminance * 0.3, skinLuminance + 5);
    }

    private static double CornerLuminance(Bitmap bitmap)
    {
        using var framebuffer = ((WriteableBitmap)bitmap).Lock();
        var cornerBytes = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(framebuffer.Address, cornerBytes, 0, 4);
        return Luminance(cornerBytes[2], cornerBytes[1], cornerBytes[0]);
    }

    private static double Luminance(byte r, byte g, byte b) => 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
