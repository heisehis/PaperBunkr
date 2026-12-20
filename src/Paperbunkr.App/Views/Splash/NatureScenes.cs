using System;
using Avalonia;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Splash;

public sealed class DuneScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var sand = SceneFrame.Mix(f.Accent, Color.FromRgb(224, 160, 94), 0.5);
        var night = f.IsLight ? Color.FromRgb(120, 62, 30) : Color.FromRgb(18, 10, 6);
        double sunY = 230 - (130 * f.In(0, 1.2));
        f.Box(SceneFrame.Vertical((f.Surface, 0), (SceneFrame.Mix(f.Surface, sand, 0.55), 1)), 0, 0, f.W, f.H);
        for (int i = 3; i >= 1; i--)
        {
            f.Dot(SceneFrame.Fill(sand, 0.1), f.W * 0.5, sunY, 64 + (i * 16) + (Math.Sin((f.T * 1.3) + i) * 2));
        }

        f.Dot(SceneFrame.Fill(SceneFrame.Mix(sand, Colors.White, 0.35)), f.W * 0.5, sunY, 64);
        for (int i = 0; i < 6; i++)
        {
            double y = sunY + 14 + (i * 9);
            f.Box(SceneFrame.Fill(SceneFrame.Mix(f.Surface, sand, 0.5)), (f.W * 0.5) - 70, y + (Math.Sin((f.T * 2) + i) * 1.2), 140, 1 + (i * 0.7));
        }

        Ridge(f, 196, 26, 0.008, f.T * 4, SceneFrame.Mix(sand, night, 0.3));
        Ridge(f, 226, 20, 0.012, (-f.T * 7) + 2, SceneFrame.Mix(sand, night, 0.55));
        Ridge(f, 264, 16, 0.009, (f.T * 11) + 4, SceneFrame.Mix(sand, night, 0.8));

        double walk = 90 + (f.T * 9);
        for (int i = 0; i < 4; i++)
        {
            double x = walk - (i * 22);
            double sx = x + (f.T * 4);
            double y = 196 + (Math.Sin(sx * 0.008) * 26) + (Math.Sin(sx * 0.0216) * 6.5) - 7;
            f.Box(SceneFrame.Fill(night), x, y, 3, 8, 1);
            f.Dot(SceneFrame.Fill(night), x + 1.5, y - 1, 2);
        }

        f.Logo(f.W * 0.5, sunY, 96, f.In(0.35, 0.6));
        var light = Color.FromRgb(251, 235, 208);
        using (f.Dc.PushOpacity(f.In(0.55, 0.5)))
        {
            f.Tracked(SceneFrame.Name, SceneFrame.Serif, 30, SceneFrame.Fill(light), f.W / 2, 250, 9, 0.5, FontWeight.SemiBold);
            f.Tracked(SceneFrame.Tagline.ToUpperInvariant(), SceneFrame.Sans, 9, SceneFrame.Fill(light, 0.8), f.W / 2, 290, 3, 0.5);
        }

        f.Box(SceneFrame.Fill(sand), 0, f.H - 3, f.W * f.Progress, 3);
        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Sans, 10, SceneFrame.Fill(light, 0.75), 14, f.H - 21);
        f.Write(f.Version, SceneFrame.Sans, 10, SceneFrame.Fill(light, 0.75), f.W - 14, f.H - 21, 1);
    }

    private static void Ridge(SceneFrame f, double baseY, double height, double frequency, double shift, Color color)
    {
        var points = new Point[42];
        for (int i = 0; i < 40; i++)
        {
            double x = i * f.W / 39;
            points[i] = new Point(x, baseY + (Math.Sin((x + shift) * frequency) * height) + (Math.Sin((x + shift) * frequency * 2.7) * height * 0.25));
        }

        points[40] = new Point(f.W, f.H);
        points[41] = new Point(0, f.H);
        f.Poly(SceneFrame.Fill(color), null, points);
    }
}

public sealed class LamplightScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var warm = Color.FromRgb(255, 196, 110);
        var page = Color.FromRgb(246, 236, 214);
        var ink = Color.FromRgb(52, 40, 28);
        double on = f.T < 0.18 ? 0 : f.T < 0.26 ? 0.8 : f.T < 0.34 ? 0.25 : f.In(0.34, 0.3);
        double mid = f.W / 2;
        f.Box(SceneFrame.Fill(Color.FromRgb(20, 15, 11)), 0, 0, f.W, f.H);
        f.Poly(SceneFrame.Fill(warm, 0.13 * on), null, new Point(mid - 22, 40), new Point(mid + 22, 40), new Point(f.W - 6, f.H), new Point(6, f.H));
        f.Box(SceneFrame.Radial((Color.FromArgb((byte)(120 * on), warm.R, warm.G, warm.B), 0), (Color.FromArgb(0, warm.R, warm.G, warm.B), 1)), 30, 80, f.W - 60, 250);

        f.Stroke(SceneFrame.Line(Color.FromRgb(120, 92, 56), 4), mid, 0, mid, 22);
        f.Poly(SceneFrame.Fill(Color.FromRgb(146, 110, 62)), null, new Point(mid - 16, 20), new Point(mid + 16, 20), new Point(mid + 34, 44), new Point(mid - 34, 44));
        f.Dot(SceneFrame.Fill(warm, on), mid, 45, 7);

        double open = f.In(0.4, 0.6);
        double half = 196 * open;
        f.Box(SceneFrame.Fill(SceneFrame.Mix(f.Accent, Colors.Black, 0.5)), mid - half - 8, 92, (half * 2) + 16, 188, 6);
        f.Box(SceneFrame.Fill(page), mid - half, 86, half, 186, 4);
        f.Box(SceneFrame.Fill(page), mid, 86, half, 186, 4);
        for (int i = 0; i < 7; i++)
        {
            f.Box(SceneFrame.Fill(ink, 0.04), mid - 8 + i, 86, 3, 186);
        }

        if (open > 0.97)
        {
            f.Logo(mid - 98, 164, 108, f.In(0.95, 0.3));
            f.Write("frontispiece", SceneFrame.Serif, 10, SceneFrame.Fill(ink, 0.6 * f.In(0.95, 0.3)), mid - 98, 234, 0.5, FontWeight.Normal, FontStyle.Italic);
            using (f.Dc.PushOpacity(f.In(0.95, 0.35)))
            {
                f.Write("Chapter One", SceneFrame.Serif, 11, SceneFrame.Fill(ink, 0.65), mid + 100, 104, 0.5, FontWeight.Normal, FontStyle.Italic);
                f.Write("Paperbunkr", SceneFrame.Serif, 30, SceneFrame.Fill(ink), mid + 100, 124, 0.5, FontWeight.Black);
                f.Stroke(SceneFrame.Line(ink, 1, 0.5), mid + 60, 168, mid + 140, 168);
                f.Write(SceneFrame.Tagline, SceneFrame.Serif, 12, SceneFrame.Fill(ink), mid + 100, 174, 0.5, FontWeight.Normal, FontStyle.Italic);
                for (int i = 0; i < 5; i++)
                {
                    f.Box(SceneFrame.Fill(ink, 0.18), mid + 30, 204 + (i * 11), i == 4 ? 84 : 140, 3);
                }
            }

            double ribbon = 30 + (170 * f.Progress);
            var red = SceneFrame.Fill(Color.FromRgb(164, 52, 44));
            f.Box(red, mid - 6, 84, 12, ribbon);
            f.Poly(red, null, new Point(mid - 6, 84 + ribbon), new Point(mid + 6, 84 + ribbon), new Point(mid + 6, 98 + ribbon), new Point(mid, 90 + ribbon), new Point(mid - 6, 98 + ribbon));
        }

        for (int i = 0; i < 24; i++)
        {
            double x = (mid - 130) + (SceneFrame.Noise(i, 1) * 260) + (Math.Sin((f.T * 0.6) + i) * 8);
            double y = 60 + (SceneFrame.Frac(SceneFrame.Noise(i, 2) - (f.T * 0.03)) * 230);
            f.Dot(SceneFrame.Fill(warm, 0.45 * on), x, y, 1.1);
        }

        f.Write(SceneFrame.Clip(f.Status, 36), SceneFrame.Serif, 11, SceneFrame.Fill(page, 0.75), 16, f.H - 24, 0, FontWeight.Normal, FontStyle.Italic);
        f.Write(f.Version, SceneFrame.Serif, 10, SceneFrame.Fill(page, 0.6), f.W - 16, f.H - 22, 1);
    }
}

public sealed class DeepSeaScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var glow = f.Accent;
        f.Box(SceneFrame.Vertical((Color.FromRgb(10, 66, 92), 0), (Color.FromRgb(4, 22, 36), 0.55), (Color.FromRgb(1, 6, 12), 1)), 0, 0, f.W, f.H);
        for (int i = 0; i < 4; i++)
        {
            double x = 60 + (i * 104) + (Math.Sin((f.T * 0.6) + i) * 18);
            f.Poly(SceneFrame.Fill(Color.FromRgb(160, 232, 255), 0.07), null, new Point(x, 0), new Point(x + 26, 0), new Point(x - 24, f.H), new Point(x - 96, f.H));
        }

        double whale = -130 + (f.T * 60);
        var shadow = SceneFrame.Fill(Colors.Black, 0.35);
        f.Dc.DrawEllipse(shadow, null, new Point(whale, 62), 62, 17);
        f.Poly(shadow, null, new Point(whale - 52, 62), new Point(whale - 92, 46 + (Math.Sin(f.T * 2) * 6)), new Point(whale - 92, 78 + (Math.Sin(f.T * 2) * 6)));

        double sink = f.In(0, 1.1);
        double y = -40 + (162 * sink) + (Math.Sin(f.T * 1.4) * 4 * sink);
        double pulse = 0.5 + (0.5 * Math.Sin(f.T * 2.4));
        for (int i = 3; i >= 1; i--)
        {
            f.Dot(SceneFrame.Fill(glow, 0.05 + (0.02 * pulse)), 160, y, 46 + (i * 15) + (pulse * 5));
        }

        f.Logo(160, y, 100);

        foreach (var (jx, jy, size, salt) in new[] { (364.0, 92.0, 1.0, 0.0), (362.0, 214.0, 0.6, 2.1) })
        {
            double bob = Math.Sin((f.T * 1.7) + salt) * 7;
            f.Dc.DrawEllipse(SceneFrame.Fill(glow, 0.2), SceneFrame.Line(glow, 1.2, 0.8), new Point(jx, jy + bob), 24 * size, (17 + (Math.Sin((f.T * 3.4) + salt) * 2)) * size);
            for (int t = -3; t <= 3; t++)
            {
                var previous = new Point(jx + (t * 6 * size), jy + bob + (12 * size));
                for (int s = 1; s <= 6; s++)
                {
                    var next = new Point(jx + (t * 6 * size) + (Math.Sin((f.T * 2.5) + s + t + salt) * 4 * size), jy + bob + (12 * size) + (s * 8 * size));
                    f.Dc.DrawLine(SceneFrame.Line(glow, 1, 0.5 - (s * 0.06)), previous, next);
                    previous = next;
                }
            }
        }

        for (int i = 0; i < 30; i++)
        {
            double x = (SceneFrame.Noise(i, 3) * f.W) + (Math.Sin((f.T * 2) + i) * 3);
            double by = f.H - (((SceneFrame.Noise(i, 4) * f.H) + (f.T * (14 + (SceneFrame.Noise(i, 5) * 28)))) % f.H);
            f.Dot(null, x, by, 1 + (SceneFrame.Noise(i, 6) * 3), SceneFrame.Line(Color.FromRgb(190, 240, 255), 0.8, 0.4));
        }

        var light = Color.FromRgb(214, 247, 255);
        using (f.Dc.PushOpacity(f.In(0.6, 0.6)))
        {
            f.Outlined(SceneFrame.Name, SceneFrame.Bebas, 58, null, SceneFrame.Line(glow, 6, 0.22), 30, 206);
            f.Write(SceneFrame.Name, SceneFrame.Bebas, 58, SceneFrame.Fill(light), 30, 206);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 12, SceneFrame.Fill(light, 0.75), 32, 266);
        }

        f.Stroke(SceneFrame.Line(light, 1, 0.35), f.W - 20, 24, f.W - 20, f.H - 52);
        double depth = 24 + ((f.H - 76) * f.Progress);
        f.Stroke(SceneFrame.Line(glow, 3), f.W - 20, 24, f.W - 20, depth);
        f.Dot(SceneFrame.Fill(glow), f.W - 20, depth, 5);
        f.Write("-" + (int)Math.Round(f.Progress * 4000) + " m", SceneFrame.Mono, 10, SceneFrame.Fill(light), f.W - 32, depth - 7, 1);
        f.Write(SceneFrame.Clip(f.Status, 36), SceneFrame.Sans, 11, SceneFrame.Fill(light, 0.7), 32, f.H - 28);
        f.Write(f.Version, SceneFrame.Sans, 9, SceneFrame.Fill(light, 0.6), f.W - 20, f.H - 20, 1);
    }
}

public sealed class ForestScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var leaf = SceneFrame.Mix(f.Accent, Color.FromRgb(52, 140, 74), 0.6);
        var deep = Color.FromRgb(6, 24, 14);
        f.Box(SceneFrame.Radial((SceneFrame.Mix(leaf, Color.FromRgb(255, 240, 170), 0.45), 0), (SceneFrame.Mix(leaf, deep, 0.55), 0.45), (deep, 1)), 0, 0, f.W, f.H);
        for (int i = 0; i < 7; i++)
        {
            double x = (i * 78) + (SceneFrame.Noise(i, 1) * 30);
            f.Box(SceneFrame.Fill(deep, 0.45), x, 0, 9 + (SceneFrame.Noise(i, 2) * 14), f.H);
        }

        f.Logo(f.W / 2, 112, 118, f.In(0.3, 0.6));
        var cream = Color.FromRgb(238, 250, 224);
        using (f.Dc.PushOpacity(f.In(0.55, 0.5)))
        {
            f.Write(SceneFrame.Name, SceneFrame.Anton, 46, SceneFrame.Fill(deep, 0.6), (f.W / 2) + 2, 182, 0.5);
            f.Write(SceneFrame.Name, SceneFrame.Anton, 46, SceneFrame.Fill(cream), f.W / 2, 180, 0.5);
            f.Write(SceneFrame.Tagline, SceneFrame.Serif, 13, SceneFrame.Fill(cream), f.W / 2, 238, 0.5, FontWeight.Normal, FontStyle.Italic);
        }

        double part = f.In(0, 1.3);
        for (int i = 0; i < 90; i++)
        {
            double side = i % 2 == 0 ? -1 : 1;
            double restX = (f.W / 2) + (side * (170 + (SceneFrame.Noise(i, 3) * 110)));
            double restY = (SceneFrame.Noise(i, 4) * (f.H + 30)) - 15;
            double startX = (f.W / 2) + (side * SceneFrame.Noise(i, 5) * 150);
            double x = startX + ((restX - startX) * part);
            double y = restY + (Math.Sin((f.T * 1.4) + i) * 2.5);
            var shade = SceneFrame.Mix(deep, leaf, SceneFrame.Noise(i, 6));
            using (f.Turn(x, y, (SceneFrame.Noise(i, 7) * 180) + (Math.Sin((f.T * 1.1) + i) * 6)))
            {
                f.Dc.DrawEllipse(SceneFrame.Fill(shade), null, new Point(x, y), 30, 13);
                f.Stroke(SceneFrame.Line(deep, 1, 0.5), x - 28, y, x + 28, y);
            }
        }

        for (int i = 0; i < 16; i++)
        {
            double x = (SceneFrame.Noise(i, 8) * f.W) + (Math.Sin((f.T * 0.9) + i) * 14);
            double y = (SceneFrame.Noise(i, 9) * f.H) + (Math.Cos((f.T * 0.7) + i) * 9);
            double blink = 0.3 + (0.7 * Math.Abs(Math.Sin((f.T * 1.8) + (i * 2))));
            f.Dot(SceneFrame.Fill(Color.FromRgb(255, 236, 140), 0.18 * blink), x, y, 6);
            f.Dot(SceneFrame.Fill(Color.FromRgb(255, 244, 180), blink), x, y, 1.6);
        }

        var vine = new Point[61];
        for (int i = 0; i < vine.Length; i++)
        {
            vine[i] = new Point(70 + (i * 5.6), f.H - 46 + (Math.Sin(i * 0.45) * 6));
        }

        f.Trace(SceneFrame.Line(cream, 2.2), vine, f.Progress);
        for (int i = 4; i < vine.Length * f.Progress; i += 7)
        {
            using (f.Turn(vine[i].X, vine[i].Y, i % 2 == 0 ? -38 : 38))
            {
                f.Dc.DrawEllipse(SceneFrame.Fill(SceneFrame.Mix(leaf, Color.FromRgb(180, 235, 130), 0.6)), null, new Point(vine[i].X + 8, vine[i].Y), 8, 3.6);
            }
        }

        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Sans, 10, SceneFrame.Fill(cream, 0.85), f.W / 2, f.H - 30, 0.5);
        f.Write(f.Version, SceneFrame.Sans, 9, SceneFrame.Fill(cream, 0.65), f.W / 2, f.H - 16, 0.5);
    }
}

public sealed class FrozenLakeScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var sky = f.IsLight ? Color.FromRgb(214, 230, 244) : Color.FromRgb(12, 20, 40);
        var peak = f.IsLight ? Color.FromRgb(118, 146, 180) : Color.FromRgb(34, 50, 78);
        var text = f.IsLight ? Color.FromRgb(26, 46, 72) : Color.FromRgb(228, 242, 255);
        f.Box(SceneFrame.Fill(sky), 0, 0, f.W, f.H);
        double aurora = f.In(0, 1.2);
        for (int band = 0; band < 3; band++)
        {
            var color = band == 1 ? Color.FromRgb(120, 120, 235) : Color.FromRgb(96, 224, 176);
            for (double x = 0; x < f.W; x += 5)
            {
                double top = 16 + (band * 18) + (Math.Sin((x * 0.018) + (f.T * 0.8) + (band * 2)) * 20);
                double length = 46 + (Math.Sin((x * 0.05) - (f.T * 1.3) + band) * 24);
                f.Box(SceneFrame.Fill(color, (f.IsLight ? 0.2 : 0.13) * aurora), x, top, 4, length, 2);
            }
        }

        double shore = 194;
        var far = new[] { new Point(0, shore), new Point(58, 118), new Point(112, 168), new Point(186, 92), new Point(268, 176), new Point(336, 122), new Point(402, 170), new Point(f.W, 134), new Point(f.W, shore) };
        f.Poly(SceneFrame.Fill(peak), null, far);
        var snow = SceneFrame.Fill(f.IsLight ? Colors.White : Color.FromRgb(200, 220, 245), 0.95);
        foreach (var (x, y) in new[] { (58.0, 118.0), (186.0, 92.0), (336.0, 122.0) })
        {
            f.Poly(snow, null, new Point(x, y), new Point(x + 17, y + 20), new Point(x + 6, y + 15), new Point(x - 1, y + 23), new Point(x - 8, y + 15), new Point(x - 15, y + 19));
        }

        f.Box(SceneFrame.Fill(SceneFrame.Mix(sky, peak, 0.35)), 0, shore, f.W, f.H - shore);
        using (f.Dc.PushClip(new Rect(0, shore, f.W, f.H - shore)))
        using (f.Dc.PushTransform(Matrix.CreateTranslation(0, -shore) * Matrix.CreateScale(1, -0.62) * Matrix.CreateTranslation(0, shore)))
        using (f.Dc.PushOpacity(0.3))
        {
            f.Poly(SceneFrame.Fill(peak), null, far);
        }

        for (int i = 0; i < 9; i++)
        {
            double y = shore + 8 + (i < 2 ? i * 9 : 92 + ((i - 2) * 4));
            f.Stroke(SceneFrame.Line(Colors.White, 0.8, 0.22), SceneFrame.Noise(i, 1) * 200, y, 240 + (SceneFrame.Noise(i, 2) * 240), y);
        }

        double settle = f.In(0.25, 0.8);
        f.Logo(f.W / 2, 108 + (42 * settle), 92, settle);
        using (f.Dc.PushOpacity(f.In(0.6, 0.5)))
        {
            f.Tracked(SceneFrame.Name, SceneFrame.Sans, 27, SceneFrame.Fill(text), f.W / 2, 224, 11, 0.5);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 12, SceneFrame.Fill(text, 0.75), f.W / 2, 266, 0.5);
        }

        for (int i = 0; i < 70; i++)
        {
            double x = (SceneFrame.Noise(i, 3) * f.W) + (Math.Sin((f.T * 0.8) + i) * 9);
            double y = ((SceneFrame.Noise(i, 4) * f.H) + (f.T * (10 + (SceneFrame.Noise(i, 5) * 26)))) % f.H;
            f.Dot(SceneFrame.Fill(f.IsLight ? Color.FromRgb(120, 150, 190) : Colors.White, 0.75), x, y, 0.7 + (SceneFrame.Noise(i, 6) * 1.8));
        }

        double reach = 130 * f.Progress;
        f.Stroke(SceneFrame.Line(text, 1.5), (f.W / 2) - reach, 294, (f.W / 2) + reach, 294);
        for (double offset = 15; offset <= reach; offset += 15)
        {
            foreach (double x in new[] { (f.W / 2) - offset, (f.W / 2) + offset })
            {
                f.Stroke(SceneFrame.Line(text, 1, 0.7), x - 3, 290, x + 3, 298);
                f.Stroke(SceneFrame.Line(text, 1, 0.7), x + 3, 290, x - 3, 298);
            }
        }

        f.Write(SceneFrame.Clip(f.Status, 40), SceneFrame.Sans, 10, SceneFrame.Fill(text, 0.8), f.W / 2, 303, 0.5);
        f.Write(f.Version, SceneFrame.Sans, 9, SceneFrame.Fill(text, 0.6), f.W - 12, f.H - 17, 1);
    }
}
