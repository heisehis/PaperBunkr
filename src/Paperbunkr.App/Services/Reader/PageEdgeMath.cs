using System;

namespace Paperbunkr.App.Services.Reader;

public static class PageEdgeMath
{
    public const double Min = 2;
    public const double Max = 24;

    public static double Width(double shareOfBook) => Min + ((Max - Min) * Math.Clamp(double.IsFinite(shareOfBook) ? shareOfBook : 0, 0, 1));
}
