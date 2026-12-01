using System;
using System.Globalization;
using FluentIcons.Common;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class ReadingModeIconConverterTests
{
    [Theory]
    [InlineData(ReadingMode.LeftToRight, Symbol.ArrowRight)]
    [InlineData(ReadingMode.HorizontalContinuous, Symbol.ArrowRight)]
    [InlineData(ReadingMode.RightToLeft, Symbol.ArrowLeft)]
    [InlineData(ReadingMode.HorizontalContinuousRightToLeft, Symbol.ArrowLeft)]
    [InlineData(ReadingMode.TopToBottom, Symbol.ArrowDown)]
    [InlineData(ReadingMode.VerticalContinuous, Symbol.ArrowDown)]
    [InlineData(ReadingMode.Webtoon, Symbol.ArrowDown)]
    public void SymbolFor_MapsEachModeToItsDirectionArrow(ReadingMode mode, Symbol expected)
    {
        Assert.Equal(expected, ReadingModeIconConverter.SymbolFor(mode));
    }

    [Fact]
    public void SymbolFor_CoversEveryReadingModeValue()
    {
        foreach (ReadingMode mode in Enum.GetValues<ReadingMode>())
        {
            var symbol = ReadingModeIconConverter.SymbolFor(mode);
            Assert.Contains(symbol, new[] { Symbol.ArrowRight, Symbol.ArrowLeft, Symbol.ArrowDown });
        }
    }

    [Fact]
    public void SymbolFor_UnrecognisedValue_FallsBackToLtrArrow()
    {
        Assert.Equal(Symbol.ArrowRight, ReadingModeIconConverter.SymbolFor((ReadingMode)999));
    }

    [Fact]
    public void Convert_ReturnsTheArrowSymbol()
    {
        var result = ReadingModeIconConverter.Instance.Convert(
            ReadingMode.RightToLeft, typeof(object), null, CultureInfo.InvariantCulture);
        Assert.Equal(Symbol.ArrowLeft, result);
    }

    [Fact]
    public void Convert_NonReadingModeInput_FallsBackToLtrArrow()
    {
        var result = ReadingModeIconConverter.Instance.Convert(
            "not a mode", typeof(object), null, CultureInfo.InvariantCulture);
        Assert.Equal(Symbol.ArrowRight, result);
    }

    [Fact]
    public void ConvertBack_Throws()
    {
        Assert.Throws<NotSupportedException>(() => ReadingModeIconConverter.Instance.ConvertBack(
            null, typeof(object), null, CultureInfo.InvariantCulture));
    }
}
