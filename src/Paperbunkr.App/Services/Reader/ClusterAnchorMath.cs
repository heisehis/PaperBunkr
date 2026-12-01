using Avalonia;

namespace Paperbunkr.App.Services.Reader;

public enum ClusterAnchor
{
    TopLeft,
    TopRight,
    BottomCenter,
}

public static class ClusterAnchorMath
{
    public const double Margin = 16;

    public static Point Place(ClusterAnchor anchor, Size host, Size cluster, double margin = Margin)
    {
        double x = anchor switch
        {
            ClusterAnchor.TopLeft => margin,
            ClusterAnchor.TopRight => host.Width - cluster.Width - margin,
            _ => (host.Width - cluster.Width) / 2,
        };
        double y = anchor == ClusterAnchor.BottomCenter ? host.Height - cluster.Height - margin : margin;

        x = System.Math.Clamp(x, 0, System.Math.Max(0, host.Width - cluster.Width));
        y = System.Math.Clamp(y, 0, System.Math.Max(0, host.Height - cluster.Height));
        return new Point(x, y);
    }
}
