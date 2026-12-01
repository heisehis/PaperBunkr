using System;
using System.Globalization;
using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class ReaderChromeTintTests
{
    private static Color ColorOf(IBrush brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    [Theory]
    [InlineData(BookTheme.Light)]
    [InlineData(BookTheme.Dark)]
    [InlineData(BookTheme.Sepia)]
    [InlineData(BookTheme.OledBlack)]
    [InlineData(BookTheme.HighContrast)]
    [InlineData(BookTheme.MatchAppSkin)]
    public void ChromeBackground_IsDeterministic(BookTheme theme)
    {
        var first = ColorOf(BookThemeBrushes.ChromeBackground(theme));
        var second = ColorOf(BookThemeBrushes.ChromeBackground(theme));
        Assert.Equal(first, second);
    }

    [Fact]
    public void MatchAppSkin_WithNoAppThemeApplied_KeepsThePreRedesignColors()
    {
        var original = BookThemeBrushes.AppColors;
        BookThemeBrushes.AppColors = () => null;
        try
        {
            Assert.Equal(Color.Parse("#CC14161B"), ColorOf(BookThemeBrushes.ChromeBackground(BookTheme.MatchAppSkin)));
            Assert.Equal(Color.Parse("#14161B"), ColorOf(BookThemeBrushes.ContentBackground(BookTheme.MatchAppSkin)));
            Assert.Equal(Color.Parse("#ECE7DB"), ColorOf(BookThemeBrushes.ContentForeground(BookTheme.MatchAppSkin)));
        }
        finally
        {
            BookThemeBrushes.AppColors = original;
        }
    }

    [Fact]
    public void MatchAppSkin_FollowsTheAppThemesReadingSurface()
    {
        var original = BookThemeBrushes.AppColors;
        BookThemeBrushes.AppColors = () => (Color.Parse("#FAF7F0"), Color.Parse("#2A2620"));
        try
        {
            Assert.Equal(Color.Parse("#FAF7F0"), ColorOf(BookThemeBrushes.ContentBackground(BookTheme.MatchAppSkin)));
            Assert.Equal(Color.Parse("#2A2620"), ColorOf(BookThemeBrushes.ContentForeground(BookTheme.MatchAppSkin)));
            Assert.Equal(Color.Parse("#CCFAF7F0"), ColorOf(BookThemeBrushes.ChromeBackground(BookTheme.MatchAppSkin)));
            Assert.Equal(Color.Parse("#2A2620"), ColorOf(BookThemeBrushes.ChromeForeground(BookTheme.MatchAppSkin)));
        }
        finally
        {
            BookThemeBrushes.AppColors = original;
        }
    }

    [Theory]
    [InlineData(BookTheme.Light, "#FFFFFF", "#1A1A1A")]
    [InlineData(BookTheme.Dark, "#1C1C1C", "#E0E0E0")]
    [InlineData(BookTheme.Sepia, "#F2E6CE", "#3A2F22")]
    [InlineData(BookTheme.OledBlack, "#000000", "#E0E0E0")]
    [InlineData(BookTheme.HighContrast, "#000000", "#FFFFFF")]
    public void EveryOtherBookTheme_KeepsItsOwnColors_WhateverTheAppThemeIs(BookTheme theme, string background, string foreground)
    {
        var original = BookThemeBrushes.AppColors;
        BookThemeBrushes.AppColors = () => (Color.Parse("#123456"), Color.Parse("#ABCDEF"));
        try
        {
            Assert.Equal(Color.Parse(background), ColorOf(BookThemeBrushes.ContentBackground(theme)));
            Assert.Equal(Color.Parse(foreground), ColorOf(BookThemeBrushes.ContentForeground(theme)));
        }
        finally
        {
            BookThemeBrushes.AppColors = original;
        }
    }

    [Fact]
    public void ChromeBackground_IsTranslucentForEveryTheme()
    {
        foreach (BookTheme theme in Enum.GetValues<BookTheme>())
        {
            byte alpha = ColorOf(BookThemeBrushes.ChromeBackground(theme)).A;
            Assert.True(alpha < 255, $"{theme}'s chrome background should be translucent, was fully opaque (A={alpha}).");
        }
    }

    [Theory]
    [InlineData(BookTheme.Light)]
    [InlineData(BookTheme.Dark)]
    [InlineData(BookTheme.Sepia)]
    [InlineData(BookTheme.OledBlack)]
    [InlineData(BookTheme.HighContrast)]
    [InlineData(BookTheme.MatchAppSkin)]
    public void ChromeForeground_MatchesContentForeground(BookTheme theme)
    {
        Assert.Equal(ColorOf(BookThemeBrushes.ContentForeground(theme)), ColorOf(BookThemeBrushes.ChromeForeground(theme)));
    }

    [Fact]
    public void ContentBackground_CoversEveryThemeValue()
    {
        foreach (BookTheme theme in Enum.GetValues<BookTheme>())
        {
            _ = BookThemeBrushes.ContentBackground(theme);
            _ = BookThemeBrushes.ContentForeground(theme);
            _ = BookThemeBrushes.ChromeBackground(theme);
        }
    }

    [Fact]
    public void BackgroundConverter_Convert_ReturnsChromeBackgroundForTheTheme()
    {
        var result = ReaderChromeBackgroundConverter.Instance.Convert(
            BookTheme.Sepia, typeof(object), null, CultureInfo.InvariantCulture);
        Assert.Equal(ColorOf(BookThemeBrushes.ChromeBackground(BookTheme.Sepia)), ColorOf(Assert.IsAssignableFrom<IBrush>(result)));
    }

    [Fact]
    public void BackgroundConverter_NonThemeInput_FallsBackToTransparent()
    {
        var result = ReaderChromeBackgroundConverter.Instance.Convert(
            "not a theme", typeof(object), null, CultureInfo.InvariantCulture);
        Assert.Equal(Brushes.Transparent, result);
    }

    [Fact]
    public void ForegroundConverter_Convert_ReturnsChromeForegroundForTheTheme()
    {
        var result = ReaderChromeForegroundConverter.Instance.Convert(
            BookTheme.Dark, typeof(object), null, CultureInfo.InvariantCulture);
        Assert.Equal(ColorOf(BookThemeBrushes.ChromeForeground(BookTheme.Dark)), ColorOf(Assert.IsAssignableFrom<IBrush>(result)));
    }

    [Fact]
    public void ConvertBack_Throws()
    {
        Assert.Throws<NotSupportedException>(() => ReaderChromeBackgroundConverter.Instance.ConvertBack(
            null, typeof(object), null, CultureInfo.InvariantCulture));
        Assert.Throws<NotSupportedException>(() => ReaderChromeForegroundConverter.Instance.ConvertBack(
            null, typeof(object), null, CultureInfo.InvariantCulture));
    }
}
