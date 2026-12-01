using System;

namespace Paperbunkr.App.Services;

public static class ImageAdjustmentMath
{
    private const float GrayRed = 0.3086f;
    private const float GrayGreen = 0.6094f;
    private const float GrayBlue = 0.082f;

    public const double WarmGreenLoss = 0.10;

    public const double WarmBlueLoss = 0.45;

    public static (float R, float G, float B) WarmthScale(double warmth)
    {
        double k = Math.Clamp(warmth, 0, 1);
        return (1f, (float)(1 - (WarmGreenLoss * k)), (float)(1 - (WarmBlueLoss * k)));
    }

    public static float[] CreateColorMatrix(double brightness, double contrast, double saturation, double warmth = 0)
    {
        double brightnessNormalized = brightness / 100.0;
        double contrastNormalized = contrast / 100.0;
        double saturationNormalized = saturation / 100.0;

        float scale = (float)(contrastNormalized + 1.0);
        float offset = (float)brightnessNormalized;
        float sat = (float)(saturationNormalized + 1.0);

        var scaleLinear = new float[3, 3] { { scale, 0, 0 }, { 0, scale, 0 }, { 0, 0, scale } };
        var scaleOffset = new float[3] { offset, offset, offset };

        var saturationLinear = new float[3, 3]
        {
            { ((1 - sat) * GrayRed) + sat, (1 - sat) * GrayGreen, (1 - sat) * GrayBlue },
            { (1 - sat) * GrayRed, ((1 - sat) * GrayGreen) + sat, (1 - sat) * GrayBlue },
            { (1 - sat) * GrayRed, (1 - sat) * GrayGreen, ((1 - sat) * GrayBlue) + sat },
        };

        var combinedLinear = new float[3, 3];
        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 3; c++)
            {
                combinedLinear[r, c] = (saturationLinear[r, 0] * scaleLinear[0, c])
                                      + (saturationLinear[r, 1] * scaleLinear[1, c])
                                      + (saturationLinear[r, 2] * scaleLinear[2, c]);
            }
        }

        var combinedOffset = new float[3];
        for (int r = 0; r < 3; r++)
        {
            combinedOffset[r] = (saturationLinear[r, 0] * scaleOffset[0])
                               + (saturationLinear[r, 1] * scaleOffset[1])
                               + (saturationLinear[r, 2] * scaleOffset[2]);
        }

        var (warmR, warmG, warmB) = WarmthScale(warmth);
        float[] rowScale = [warmR, warmG, warmB];
        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 3; c++)
            {
                combinedLinear[r, c] *= rowScale[r];
            }

            combinedOffset[r] *= rowScale[r];
        }

        return new float[]
        {
            combinedLinear[0, 0], combinedLinear[0, 1], combinedLinear[0, 2], 0, combinedOffset[0],
            combinedLinear[1, 0], combinedLinear[1, 1], combinedLinear[1, 2], 0, combinedOffset[1],
            combinedLinear[2, 0], combinedLinear[2, 1], combinedLinear[2, 2], 0, combinedOffset[2],
            0, 0, 0, 1, 0,
        };
    }

    public static byte[] CreateGammaTable(double gamma)
    {
        double gammaValue = Math.Clamp(1.0 + (gamma / 100.0), 0.2, 5.0);
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            table[i] = (byte)Math.Min(255.0, (255.0 * Math.Pow(i / 255.0, 1.0 / gammaValue)) + 0.5);
        }

        return table;
    }

    public static byte[] CreateIdentityTable()
    {
        var table = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            table[i] = (byte)i;
        }

        return table;
    }

    public static bool IsIdentity(double brightness, double contrast, double saturation, double gamma, double warmth = 0, int sharpen = 0) =>
        brightness == 0 && contrast == 0 && saturation == 0 && gamma == 0 && warmth == 0 && sharpen == 0;

    public static bool NeedsLevels(float blackPoint, float whitePoint) => whitePoint < 0.95f || blackPoint > 0.05f;

    public static float[] CreateLevelsMatrix(float blackPoint, float whitePoint)
    {
        float range = Math.Max(whitePoint - blackPoint, 0.05f);
        float scale = 1f / range;
        float offset = -blackPoint * scale;
        return
        [
            scale, 0, 0, 0, offset,
            0, scale, 0, 0, offset,
            0, 0, scale, 0, offset,
            0, 0, 0, 1, 0,
        ];
    }

    public const int MaxSharpen = 3;

    public static float[] CreateSharpenKernel(int level)
    {
        int clamped = Math.Clamp(level, 1, MaxSharpen);
        int centre = (4 - clamped) * 5;
        int divisor = centre - 4;
        if (divisor == 0)
        {
            divisor = 1;
        }

        float d = divisor;
        return [0, -1 / d, 0, -1 / d, centre / d, -1 / d, 0, -1 / d, 0];
    }
}
