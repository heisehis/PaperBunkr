using System;
using Avalonia;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Splash;

public sealed class GoldenCoverScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var yellow = Color.FromRgb(255, 208, 46);
        var red = Color.FromRgb(188, 38, 30);
        var cream = Color.FromRgb(250, 238, 206);
        var black = Color.FromRgb(24, 18, 12);
        var center = new Point(f.W * 0.5, 188);
        f.Box(SceneFrame.Fill(SceneFrame.Mix(f.Surface, red, 0.35)), 0, 0, f.W, f.H);
        for (int i = 0; i < 18; i++)
        {
            double a = (i * Math.PI / 9) + (f.T * 0.12);
            f.Poly(SceneFrame.Fill(yellow, 0.3 * f.In(0, 0.6)), null, center,
                new Point(center.X + (Math.Cos(a) * 460), center.Y + (Math.Sin(a) * 460)),
                new Point(center.X + (Math.Cos(a + 0.16) * 460), center.Y + (Math.Sin(a + 0.16) * 460)));
        }

        double banner = f.Pop(0.1, 0.5);
        double top = 16 - ((1 - banner) * 90);
        f.Poly(SceneFrame.Fill(red), SceneFrame.Line(black, 3),
            new Point(22, top + 12), new Point(f.W - 22, top), new Point(f.W - 30, top + 76), new Point(30, top + 86));
        f.Outlined(SceneFrame.Name, SceneFrame.Anton, 56, SceneFrame.Fill(black), SceneFrame.Line(black, 7), (f.W / 2) + 3, top + 9, 0.5);
        f.Outlined(SceneFrame.Name, SceneFrame.Anton, 56, SceneFrame.Fill(yellow), SceneFrame.Line(black, 1.5), f.W / 2, top + 5, 0.5);

        double hero = f.Pop(0.35, 0.5);
        f.Dot(SceneFrame.Fill(cream), center.X, center.Y, 70 * hero, SceneFrame.Line(black, 3));
        f.Logo(center.X, center.Y, 112 * hero);

        double badge = f.Pop(0.65, 0.4);
        using (f.Turn(66, 160, -10, badge))
        {
            f.Dot(SceneFrame.Fill(cream), 66, 160, 34, SceneFrame.Line(black, 2.5));
            f.Write("FREE", SceneFrame.Anton, 19, SceneFrame.Fill(red), 66, 142, 0.5);
            f.Write("FOREVER", SceneFrame.Bebas, 12, SceneFrame.Fill(black), 66, 167, 0.5);
        }

        using (f.Turn(f.W - 66, 160, 8, f.Pop(0.75, 0.4)))
        {
            f.Box(SceneFrame.Fill(cream), f.W - 116, 132, 100, 56, 3, SceneFrame.Line(black, 2.5));
            f.Write("No. 1", SceneFrame.Anton, 20, SceneFrame.Fill(black), f.W - 66, 134, 0.5);
            f.Write(f.Version.Replace("Paperbunkr ", string.Empty), SceneFrame.Bebas, 12, SceneFrame.Fill(red), f.W - 66, 168, 0.5);
        }

        double strip = f.In(0.55, 0.4);
        f.Box(SceneFrame.Fill(yellow, strip), 0, 266, f.W, 26);
        f.Write("YOUR COMICS!  YOUR MACHINE!", SceneFrame.Anton, 14, SceneFrame.Fill(black, strip), f.W / 2, 269, 0.5);
        f.Box(SceneFrame.Fill(black), 0, 292, f.W, f.H - 292);
        for (int i = 0; i < 10; i++)
        {
            bool lit = f.Progress * 10 >= i + 0.5;
            f.Write("★", SceneFrame.Sans, 14, SceneFrame.Fill(lit ? yellow : cream, lit ? 1 : 0.25), 18 + (i * 16), 299);
        }

        f.Write(SceneFrame.Clip(f.Status, 32), SceneFrame.Sans, 11, SceneFrame.Fill(cream), f.W - 16, 302, 1);
    }
}

public sealed class MangaPageScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var paper = Color.FromRgb(250, 248, 242);
        var black = Color.FromRgb(18, 16, 14);
        f.Box(SceneFrame.Fill(black), 0, 0, f.W, f.H);

        double rise = (1 - f.In(0, 0.35)) * -320;
        var big = SceneFrame.Shape(new Point(10, 10 + rise), new Point(300, 10 + rise), new Point(268, 252 + rise), new Point(10, 252 + rise));
        f.Dc.DrawGeometry(SceneFrame.Fill(paper), null, big);
        using (f.Dc.PushGeometryClip(big))
        {
            var focus = new Point(138, 132);
            for (int i = 0; i < 90; i++)
            {
                double angle = i * Math.PI * 2 / 90;
                double inner = 78 + (SceneFrame.Noise(i, (int)(f.T * 8) % 3) * 46);
                f.Poly(SceneFrame.Fill(black, 0.85), null,
                    new Point(focus.X + (Math.Cos(angle) * inner), focus.Y + (Math.Sin(angle) * inner)),
                    new Point(focus.X + (Math.Cos(angle - 0.012) * 320), focus.Y + (Math.Sin(angle - 0.012) * 320)),
                    new Point(focus.X + (Math.Cos(angle + 0.012) * 320), focus.Y + (Math.Sin(angle + 0.012) * 320)));
            }

            f.Logo(focus.X, focus.Y, 126 * f.Pop(0.3, 0.4));
        }

        double bx = (1 - f.In(0.12, 0.35)) * 220;
        var side = SceneFrame.Shape(new Point(308 + bx, 10), new Point(f.W - 10 + bx, 10), new Point(f.W - 10 + bx, 252), new Point(276 + bx, 252));
        f.Dc.DrawGeometry(SceneFrame.Fill(paper), null, side);
        using (f.Dc.PushGeometryClip(side))
        {
            for (double y = 14; y < 252; y += 6)
            {
                for (double x = 278 + ((int)(y / 6) % 2 * 3); x < f.W; x += 6)
                {
                    f.Dot(SceneFrame.Fill(black, 0.55), x + bx, y, 0.4 + (1.6 * (y / 252)));
                }
            }

            const string kana = "ペーパーバンカー";
            f.Box(SceneFrame.Fill(paper), f.W - 52 + bx, 20, 30, (kana.Length * 24) + 12, 2, SceneFrame.Line(black, 2));
            for (int i = 0; i < kana.Length; i++)
            {
                double shown = f.In(0.4 + (i * 0.05), 0.15);
                if (kana[i] == 'ー')
                {
                    f.Stroke(SceneFrame.Line(black, 2.6, shown), f.W - 37 + bx, 30 + (i * 24), f.W - 37 + bx, 45 + (i * 24));
                }
                else
                {
                    f.Write(kana[i].ToString(), SceneFrame.Sans, 18, SceneFrame.Fill(black, shown), f.W - 37 + bx, 26 + (i * 24), 0.5, FontWeight.Black);
                }
            }
        }

        double slam = f.Pop(0.55, 0.3);
        using (f.Turn(342, 214, -12, 2.2 - (1.2 * slam)))
        using (f.Dc.PushOpacity(Math.Clamp(slam, 0, 1)))
        {
            f.Outlined("ドン!", SceneFrame.Sans, 46, SceneFrame.Fill(f.Accent), SceneFrame.Line(black, 4), 342, 186, 0.5);
        }

        double cy = (1 - f.In(0.24, 0.35)) * 100;
        f.Box(SceneFrame.Fill(paper), 10, 262 + cy, f.W - 20, f.H - 272);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 36, SceneFrame.Fill(black), 22, 262 + cy);
        f.Write(SceneFrame.Tagline, SceneFrame.Sans, 10, SceneFrame.Fill(black, 0.7), 24, 309 + cy, 0, FontWeight.Bold);
        f.Box(null, 232, 274 + cy, 232, 12, 0, SceneFrame.Line(black, 2));
        for (double x = 236; x < 232 + (232 * f.Progress); x += 5)
        {
            f.Dot(SceneFrame.Fill(black), x, 277 + cy, 1.4);
            f.Dot(SceneFrame.Fill(black), x + 2.5, 281 + cy, 1.4);
        }

        f.Write(SceneFrame.Clip(f.Status, 30), SceneFrame.Sans, 10, SceneFrame.Fill(black), 232, 294 + cy);
        f.Write(f.Version, SceneFrame.Sans, 9, SceneFrame.Fill(black, 0.6), f.W - 16, 309 + cy, 1);
    }
}

public sealed class InkBrushScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        Blot(f, 330, 140, 112 * f.In(0, 0.9), f.Accent, 1, 3);
        Blot(f, 352, 118, 58 * f.In(0.2, 0.9), SceneFrame.Mix(f.Accent, Colors.Black, 0.45), 0.8, 11);
        for (int i = 0; i < 46; i++)
        {
            double angle = SceneFrame.Noise(i, 21) * Math.PI * 2;
            double reach = (112 + (SceneFrame.Noise(i, 22) * 90)) * f.In(0.1 + (SceneFrame.Noise(i, 23) * 0.3), 0.3);
            f.Dot(SceneFrame.Fill(f.Accent, 0.85), 330 + (Math.Cos(angle) * reach), 140 + (Math.Sin(angle) * reach), 0.8 + (SceneFrame.Noise(i, 24) * 3.4));
        }

        double drip = f.In(0.8, 2.0);
        f.Box(SceneFrame.Fill(f.Accent), 296, 218, 7, 56 * drip, 3.5);
        f.Dot(SceneFrame.Fill(f.Accent), 299.5, 218 + (56 * drip), 5.5 * drip);
        f.Logo(330, 140, 138, f.In(0.45, 0.4));

        using (f.Dc.PushClip(new Rect(0, 0, 20 + (260 * f.In(0.3, 0.55)), f.H)))
        {
            for (int i = 0; i < 26; i++)
            {
                double y = 204 + i;
                double ragged = SceneFrame.Noise(i, 31) * 26;
                f.Stroke(SceneFrame.Line(f.Accent, 1.3, 0.95), 18 + (ragged * 0.4), y + 6, 236 + ragged, y - 4);
            }
        }

        using (f.Dc.PushOpacity(f.In(0.5, 0.35)))
        {
            f.Write("PAPER", SceneFrame.Anton, 68, SceneFrame.Fill(f.Ink), 24, 34);
            f.Write("BUNKR", SceneFrame.Anton, 68, SceneFrame.Fill(f.Ink), 24, 112);
            f.Write(SceneFrame.Tagline.ToUpperInvariant(), SceneFrame.Bebas, 16, SceneFrame.Fill(Colors.White), 32, 205);
        }

        f.Stroke(SceneFrame.Line(f.Ink, 1, 0.3), 24, f.H - 54, f.W - 24, f.H - 54);
        f.Stroke(SceneFrame.Line(f.Accent, 4), 24, f.H - 54, 24 + ((f.W - 48) * f.Progress), f.H - 54);
        f.Dot(SceneFrame.Fill(f.Accent), 24 + ((f.W - 48) * f.Progress), f.H - 54, 5);
        f.Write(SceneFrame.Clip(f.Status, 40), SceneFrame.Sans, 11, SceneFrame.Fill(f.Muted), 24, f.H - 42);
        f.Write(f.Version, SceneFrame.Sans, 10, SceneFrame.Fill(f.Muted), f.W - 24, f.H - 42, 1);
    }

    private static void Blot(SceneFrame f, double x, double y, double radius, Color color, double alpha, int salt)
    {
        if (radius < 2)
        {
            return;
        }

        var points = new Point[64];
        for (int i = 0; i < points.Length; i++)
        {
            double angle = i * Math.PI * 2 / points.Length;
            double r = radius * (0.82 + (SceneFrame.Noise(i / 3, salt) * 0.26) + (i % 2 * SceneFrame.Noise(i, salt + 1) * 0.12));
            points[i] = new Point(x + (Math.Cos(angle) * r), y + (Math.Sin(angle) * r));
        }

        f.Poly(SceneFrame.Fill(color, alpha), null, points);
    }
}

public sealed class PosterBlockScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var ink = SceneFrame.Fill(f.Ink);
        double a = f.In(0, 0.35);
        f.Box(ink, 0, 0, f.W * a, 168);
        f.Box(SceneFrame.Fill(f.Accent), f.W - (166 * f.In(0.15, 0.35)), 0, 166, 168);
        f.Box(SceneFrame.Fill(f.Surface), 22, 24, 122, 120);
        f.Logo(83, 84, 108, a);
        f.Write((int)Math.Round(f.Progress * 100) + "%", SceneFrame.Anton, 56, SceneFrame.Fill(f.Surface), f.W - 83, 44, 0.5);
        using (f.Dc.PushOpacity(f.In(0.25, 0.3)))
        {
            f.Write(SceneFrame.Name, SceneFrame.Anton, 82, ink, 20, 164);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 18, ink, 24, 262, 0, FontWeight.Bold);
        }

        f.Box(null, 20, f.H - 46, f.W - 40, 16, 0, SceneFrame.Line(f.Ink, 2));
        f.Box(ink, 20, f.H - 46, (f.W - 40) * f.Progress, 16);
        f.Write(SceneFrame.Clip(f.Status, 40), SceneFrame.Sans, 13, ink, 20, f.H - 24, 0, FontWeight.Bold);
        f.Write(f.Version, SceneFrame.Sans, 11, ink, f.W - 20, f.H - 22, 1);
    }
}

public sealed class SignalShapesScene : SplashScene
{
    private static readonly Color[] Palette =
    {
        Color.FromRgb(230, 159, 0), Color.FromRgb(86, 180, 233), Color.FromRgb(0, 158, 115), Color.FromRgb(204, 121, 167), Color.FromRgb(240, 228, 66),
    };

    public override void Draw(SceneFrame f)
    {
        var center = new Point(f.W / 2, 104);
        for (int i = 0; i < 5; i++)
        {
            double arrive = f.In(0.06 * i, 0.7);
            double angle = (i * Math.PI * 2 / 5) - (Math.PI / 2) + (f.T * 0.18);
            double radius = 84 + ((1 - arrive) * 280);
            var p = new Point(center.X + (Math.Cos(angle) * radius * 1.7), center.Y + (Math.Sin(angle) * radius * 0.82));
            f.Stroke(SceneFrame.Line(Palette[i], 1.5, 0.45 * arrive), center.X, center.Y, p.X, p.Y);
            Mark(f, i, p.X, p.Y, 13, true);
        }

        f.Dot(SceneFrame.Fill(f.Surface), center.X, center.Y, 64);
        f.Logo(center.X, center.Y, 118, f.In(0.35, 0.4));
        using (f.Dc.PushOpacity(f.In(0.45, 0.35)))
        {
            f.Tracked(SceneFrame.Name, SceneFrame.Bebas, 50, SceneFrame.Fill(f.Ink), f.W / 2, 194, 5, 0.5);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 13, SceneFrame.Fill(f.Ink), f.W / 2, 246, 0.5);
        }

        for (int i = 0; i < 5; i++)
        {
            Mark(f, i, (f.W / 2) - 72 + (i * 36), f.H - 52, 9, f.Progress >= ((i + 1) / 5.0) - 0.1);
        }

        f.Write((int)Math.Round(f.Progress * 100) + "%  ·  " + SceneFrame.Clip(f.Status, 34), SceneFrame.Sans, 11, SceneFrame.Fill(f.Ink), f.W / 2, f.H - 34, 0.5);
        f.Write(f.Version, SceneFrame.Sans, 9, SceneFrame.Fill(f.Muted), f.W - 14, f.H - 18, 1);
    }

    private static void Mark(SceneFrame f, int kind, double x, double y, double r, bool filled)
    {
        var color = Palette[kind];
        IBrush? fill = filled ? SceneFrame.Fill(color) : null;
        var pen = SceneFrame.Line(color, 2);
        switch (kind)
        {
            case 0:
                f.Dot(fill, x, y, r, pen);
                break;
            case 1:
                f.Box(fill, x - r, y - r, r * 2, r * 2, 0, pen);
                break;
            case 2:
                f.Poly(fill, pen, new Point(x, y - r - 2), new Point(x + r + 1, y + r), new Point(x - r - 1, y + r));
                break;
            case 3:
                f.Poly(fill, pen, new Point(x, y - r - 3), new Point(x + r + 3, y), new Point(x, y + r + 3), new Point(x - r - 3, y));
                break;
            default:
                var star = new Point[10];
                for (int i = 0; i < 10; i++)
                {
                    double a = (i * Math.PI / 5) - (Math.PI / 2);
                    double radius = i % 2 == 0 ? r + 4 : r * 0.5;
                    star[i] = new Point(x + (Math.Cos(a) * radius), y + (Math.Sin(a) * radius));
                }

                f.Poly(fill, pen, star);
                break;
        }
    }
}
