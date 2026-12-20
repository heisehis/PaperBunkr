using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Paperbunkr.App.Views.Splash;

public abstract class SplashScene
{
    public abstract void Draw(SceneFrame f);
}

public sealed class SceneFrame
{
    private static Bitmap? s_logo;

    public static readonly FontFamily Anton = new("avares://Paperbunkr.App/Assets/Fonts/#Anton");
    public static readonly FontFamily Bebas = new("avares://Paperbunkr.App/Assets/Fonts/#Bebas Neue");
    public static readonly FontFamily Sans = new("avares://Paperbunkr.App/Assets/Fonts/#Instrument Sans, Segoe UI, sans-serif");
    public static readonly FontFamily Serif = new("avares://Paperbunkr.App/Assets/Fonts/#Source Serif 4, Georgia, serif");
    public static readonly FontFamily Mono = new("Cascadia Code, Consolas, monospace");

    public const string Name = "PAPERBUNKR";
    public const string Tagline = "Your comics. Your machine";

    public required DrawingContext Dc { get; init; }
    public required double W { get; init; }
    public required double H { get; init; }
    public required double T { get; init; }
    public required Color Surface { get; init; }
    public required Color Ink { get; init; }
    public required Color Accent { get; init; }
    public double Progress { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;

    public bool IsLight => (0.299 * Surface.R) + (0.587 * Surface.G) + (0.114 * Surface.B) > 140;

    public Color Muted => Mix(Surface, Ink, 0.7);

    public static Color Mix(Color a, Color b, double amount) => Color.FromRgb(
        (byte)(a.R + ((b.R - a.R) * amount)),
        (byte)(a.G + ((b.G - a.G) * amount)),
        (byte)(a.B + ((b.B - a.B) * amount)));

    public static IBrush Fill(Color color, double alpha = 1) =>
        new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), color.R, color.G, color.B));

    public static Pen Line(Color color, double thickness, double alpha = 1) => new(Fill(color, alpha), thickness);

    public static double Frac(double v) => v - Math.Floor(v);

    public static double Noise(int i, int salt) => Frac(Math.Sin((i * 127.1) + (salt * 311.7)) * 43758.5453);

    public double In(double delay, double duration)
    {
        double x = Math.Clamp((T - delay) / duration, 0, 1);
        return 1 - Math.Pow(1 - x, 3);
    }

    public double Pop(double delay, double duration)
    {
        double x = Math.Clamp((T - delay) / duration, 0, 1);
        double k = x - 1;
        return x <= 0 ? 0 : 1 + (2.7 * k * k * k) + (1.7 * k * k);
    }

    public static string Clip(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";

    public FormattedText Text(string text, FontFamily family, double size, IBrush brush, FontWeight weight = FontWeight.Normal, FontStyle style = FontStyle.Normal) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, style, weight), size, brush);

    public double Write(string text, FontFamily family, double size, IBrush brush, double x, double y, double align = 0, FontWeight weight = FontWeight.Normal, FontStyle style = FontStyle.Normal)
    {
        var formatted = Text(text, family, size, brush, weight, style);
        Dc.DrawText(formatted, new Point(x - (formatted.Width * align), y));
        return formatted.Width;
    }

    public void Tracked(string text, FontFamily family, double size, IBrush brush, double x, double y, double tracking, double align = 0, FontWeight weight = FontWeight.Normal)
    {
        double width = -tracking;
        foreach (char c in text)
        {
            width += Text(c.ToString(), family, size, brush, weight).WidthIncludingTrailingWhitespace + tracking;
        }

        double cursor = x - (width * align);
        foreach (char c in text)
        {
            var formatted = Text(c.ToString(), family, size, brush, weight);
            Dc.DrawText(formatted, new Point(cursor, y));
            cursor += formatted.WidthIncludingTrailingWhitespace + tracking;
        }
    }

    public void Outlined(string text, FontFamily family, double size, IBrush? fill, IPen pen, double x, double y, double align = 0)
    {
        var formatted = Text(text, family, size, Brushes.Black);
        var geometry = formatted.BuildGeometry(new Point(x - (formatted.Width * align), y));
        if (geometry is not null)
        {
            Dc.DrawGeometry(fill, pen, geometry);
        }
    }

    public void Logo(double cx, double cy, double size, double opacity = 1)
    {
        if (opacity <= 0.001 || size <= 0.5)
        {
            return;
        }

        s_logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://Paperbunkr.App/Assets/paperbunkr-logo-splash.png")));
        using (Dc.PushOpacity(Math.Clamp(opacity, 0, 1)))
        {
            Dc.DrawImage(s_logo, new Rect(cx - (size / 2), cy - (size / 2), size, size));
        }
    }

    public void Box(IBrush? fill, double x, double y, double w, double h, double radius = 0, IPen? pen = null)
    {
        if (w <= 0 || h <= 0)
        {
            return;
        }

        Dc.DrawRectangle(fill, pen, new Rect(x, y, w, h), radius, radius);
    }

    public void Dot(IBrush? fill, double x, double y, double r, IPen? pen = null) => Dc.DrawEllipse(fill, pen, new Point(x, y), r, r);

    public void Stroke(IPen pen, double x1, double y1, double x2, double y2) => Dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));

    public static StreamGeometry Shape(params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], true);
            for (int i = 1; i < points.Length; i++)
            {
                g.LineTo(points[i]);
            }

            g.EndFigure(true);
        }

        return geometry;
    }

    public void Poly(IBrush? fill, IPen? pen, params Point[] points) => Dc.DrawGeometry(fill, pen, Shape(points));

    public void Trace(IPen pen, IReadOnlyList<Point> points, double amount)
    {
        double total = 0;
        for (int i = 1; i < points.Count; i++)
        {
            total += Point.Distance(points[i - 1], points[i]);
        }

        double left = total * Math.Clamp(amount, 0, 1);
        for (int i = 1; i < points.Count && left > 0; i++)
        {
            var a = points[i - 1];
            var b = points[i];
            double length = Point.Distance(a, b);
            double part = length <= 0 ? 0 : Math.Min(1, left / length);
            Dc.DrawLine(pen, a, new Point(a.X + ((b.X - a.X) * part), a.Y + ((b.Y - a.Y) * part)));
            left -= length;
        }
    }

    public DrawingContext.PushedState Turn(double cx, double cy, double degrees, double scale = 1) =>
        Dc.PushTransform(Matrix.CreateTranslation(-cx, -cy) * Matrix.CreateScale(scale, scale) * Matrix.CreateRotation(degrees * Math.PI / 180) * Matrix.CreateTranslation(cx, cy));

    public static LinearGradientBrush Vertical(params (Color Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        };
        foreach (var (color, offset) in stops)
        {
            brush.GradientStops.Add(new GradientStop(color, offset));
        }

        return brush;
    }

    public static RadialGradientBrush Radial(params (Color Color, double Offset)[] stops)
    {
        var brush = new RadialGradientBrush();
        foreach (var (color, offset) in stops)
        {
            brush.GradientStops.Add(new GradientStop(color, offset));
        }

        return brush;
    }
}

public static class SplashScenes
{
    public static SplashScene? Create(string effect) => effect switch
    {
        "welcome-cover" => new ShelfScene(),
        "ticker" => new BroadsheetScene(),
        "kraft-fiber" => new ParcelScene(),
        "risograph-register" => new RisographScene(),
        "graphite-hatch" => new SketchScene(),
        "daylight-paper" => new FoldedPaperScene(),
        "golden-sunburst" => new GoldenCoverScene(),
        "screentone-impact" => new MangaPageScene(),
        "crimson-ink" => new InkBrushScene(),
        "contrast-hardline" => new PosterBlockScene(),
        "colorblind-signal" => new SignalShapesScene(),
        "arcade-grid" => new ArcadeScene(),
        "matrix-rain" => new TerminalScene(),
        "tokyo-neon" => new NeonStreetScene(),
        "sunset-marquee" => new MarqueeScene(),
        "blueprint-draft" => new DraftingScene(),
        "windows-ribbon" => new GlassBloomScene(),
        "dune-heat" => new DuneScene(),
        "reading-lamplight" => new LamplightScene(),
        "abyss-current" => new DeepSeaScene(),
        "canopy-leaves" => new ForestScene(),
        "nordic-snow" => new FrozenLakeScene(),
        _ => null,
    };
}
