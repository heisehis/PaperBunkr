using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class ImageAdjustmentMathTests
{
    [Fact]
    public void CreateColorMatrix_AllZero_ReturnsSkiaIdentity()
    {
        var matrix = ImageAdjustmentMath.CreateColorMatrix(brightness: 0, contrast: 0, saturation: 0);

        Assert.Equal(new float[]
        {
            1, 0, 0, 0, 0,
            0, 1, 0, 0, 0,
            0, 0, 1, 0, 0,
            0, 0, 0, 1, 0,
        }, matrix);
    }

    [Fact]
    public void CreateColorMatrix_Brightness100_AddsFullNormalizedOffset_ToEveryChannel()
    {
        var matrix = ImageAdjustmentMath.CreateColorMatrix(brightness: 100, contrast: 0, saturation: 0);

        Assert.Equal(1f, matrix[4]);
        Assert.Equal(1f, matrix[9]);
        Assert.Equal(1f, matrix[14]);
        Assert.Equal(1, matrix[18]);
    }

    [Fact]
    public void CreateColorMatrix_ContrastMinus100_ZerosOutTheScale()
    {
        var matrix = ImageAdjustmentMath.CreateColorMatrix(brightness: 0, contrast: -100, saturation: 0);

        Assert.Equal(0, matrix[0]);
        Assert.Equal(0, matrix[6]);
        Assert.Equal(0, matrix[12]);
        Assert.Equal(0, matrix[4]);
    }

    [Fact]
    public void CreateColorMatrix_SaturationMinus100_ProducesGrayscaleWeights()
    {
        var matrix = ImageAdjustmentMath.CreateColorMatrix(brightness: 0, contrast: 0, saturation: -100);

        Assert.Equal(0.3086f, matrix[0], 4);
        Assert.Equal(0.6094f, matrix[1], 4);
        Assert.Equal(0.082f, matrix[2], 4);
        Assert.Equal(0.3086f, matrix[5], 4);
        Assert.Equal(0.6094f, matrix[6], 4);
        Assert.Equal(0.082f, matrix[7], 4);
    }

    [Fact]
    public void CreateGammaTable_ZeroGamma_IsIdentityTable()
    {
        var table = ImageAdjustmentMath.CreateGammaTable(0);

        for (int i = 0; i < 256; i++)
        {
            Assert.Equal((byte)i, table[i]);
        }
    }

    [Fact]
    public void CreateGammaTable_EndpointsAlwaysMapToThemselves_RegardlessOfGamma()
    {
        var table = ImageAdjustmentMath.CreateGammaTable(75);

        Assert.Equal(0, table[0]);
        Assert.Equal(255, table[255]);
    }

    [Fact]
    public void CreateGammaTable_ClampsExtremeGamma_ToCEsOwnZeroPointTwoToFiveRange()
    {
        var table = ImageAdjustmentMath.CreateGammaTable(-1000);

        Assert.Equal(0, table[0]);
        Assert.Equal(255, table[255]);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, true)]
    [InlineData(1, 0, 0, 0, false)]
    [InlineData(0, -1, 0, 0, false)]
    [InlineData(0, 0, 1, 0, false)]
    [InlineData(0, 0, 0, 1, false)]
    public void IsIdentity_TrueOnlyWhenEveryChannelIsZero(double brightness, double contrast, double saturation, double gamma, bool expected)
    {
        Assert.Equal(expected, ImageAdjustmentMath.IsIdentity(brightness, contrast, saturation, gamma));
    }
}
