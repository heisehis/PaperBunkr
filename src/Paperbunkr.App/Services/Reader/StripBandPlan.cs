using System;

namespace Paperbunkr.App.Services.Reader;

internal enum StripReach
{
    Visible,

    Near,

    Far,
}

internal readonly record struct StripBandPlan(int DecodeMin, int DecodeMax, int PrefetchMin, int PrefetchMax, int KeepMin, int KeepMax)
{
    public const int Margin = 1;

    public const int MaxPrefetch = 1;

    public const int KeepSlack = 1;

    public const int VisibleBands = 2;

    public const int EdgeBands = 2;

    public const int MaxResidentBands = VisibleBands + (2 * (Margin + MaxPrefetch + KeepSlack)) + (2 * EdgeBands);

    public static StripBandPlan EdgeOnly(int minBand, int maxBand) => new(
        DecodeMin: Math.Max(0, minBand),
        DecodeMax: maxBand,
        PrefetchMin: Math.Max(0, minBand),
        PrefetchMax: maxBand,
        KeepMin: minBand - KeepSlack,
        KeepMax: maxBand + KeepSlack);

    public static (StripReach Reach, int MinBand, int MaxBand) BandsInView(
        double stripStart, double displayLength, double nativeLength, double viewportStart, double viewportEnd, int bandHeight)
    {
        if (nativeLength <= 0 || displayLength <= 0 || bandHeight <= 0)
        {
            return (StripReach.Far, 0, 0);
        }

        int bandCount = Math.Max(1, (int)Math.Ceiling(nativeLength / bandHeight));
        double stripEnd = stripStart + displayLength;
        double visibleStart = Math.Max(stripStart, viewportStart) - stripStart;
        double visibleEnd = Math.Min(stripEnd, viewportEnd) - stripStart;
        if (visibleEnd > visibleStart)
        {
            double scale = displayLength / nativeLength;
            int min = Math.Clamp((int)Math.Floor(visibleStart / scale / bandHeight), 0, bandCount - 1);
            int max = Math.Clamp((int)Math.Floor(visibleEnd / scale / bandHeight), 0, bandCount - 1);
            return (StripReach.Visible, min, max);
        }

        double viewportLength = Math.Max(0, viewportEnd - viewportStart);
        if (stripStart >= viewportEnd && stripStart - viewportEnd <= viewportLength)
        {
            return (StripReach.Near, 0, 0);
        }

        if (stripEnd <= viewportStart && viewportStart - stripEnd <= viewportLength)
        {
            return (StripReach.Near, bandCount - 1, bandCount - 1);
        }

        return (StripReach.Far, 0, 0);
    }

    public static StripBandPlan For(int minBand, int maxBand, int fringeAboveMinimum)
    {
        int prefetch = 1 + Math.Clamp(fringeAboveMinimum / 2, 0, MaxPrefetch - 1);
        int reach = Margin + prefetch;
        return new StripBandPlan(
            DecodeMin: Math.Max(0, minBand - Margin),
            DecodeMax: maxBand + Margin,
            PrefetchMin: Math.Max(0, minBand - reach),
            PrefetchMax: maxBand + reach,
            KeepMin: minBand - reach - KeepSlack,
            KeepMax: maxBand + reach + KeepSlack);
    }
}
