using System;
using Avalonia;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Splash;

public sealed class ArcadeScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var cyan = Color.FromRgb(1, 205, 254);
        var yellow = Color.FromRgb(255, 251, 150);
        for (int i = 0; i < 40; i++)
        {
            double twinkle = 0.25 + (0.75 * Math.Abs(Math.Sin((f.T * 2) + i)));
            f.Box(SceneFrame.Fill(f.Ink, twinkle * 0.6), SceneFrame.Noise(i, 1) * f.W, SceneFrame.Noise(i, 2) * 190, 2, 2);
        }

        double horizon = 214;
        var grid = SceneFrame.Line(f.Accent, 1, 0.55);
        for (int i = 0; i < 12; i++)
        {
            double k = SceneFrame.Frac((i / 12.0) + (f.T * 0.22));
            double y = horizon + (k * k * (f.H - horizon));
            f.Stroke(grid, 0, y, f.W, y);
        }

        for (int i = -10; i <= 10; i++)
        {
            f.Stroke(grid, (f.W / 2) + (i * 14), horizon, (f.W / 2) + (i * 72), f.H);
        }

        double ty = 20 - ((1 - f.Pop(0.1, 0.5)) * 90);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 66, SceneFrame.Fill(cyan), (f.W / 2) - 4, ty - 2, 0.5);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 66, SceneFrame.Fill(f.Accent), (f.W / 2) + 4, ty + 4, 0.5);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 66, SceneFrame.Fill(yellow), f.W / 2, ty, 0.5);
        f.Tracked(SceneFrame.Tagline.ToUpperInvariant(), SceneFrame.Mono, 11, SceneFrame.Fill(cyan, f.In(0.35, 0.3)), f.W / 2, 108, 2, 0.5);

        double bounce = Math.Abs(Math.Sin(f.T * 3.2)) * 16 * f.In(0.6, 0.3);
        f.Dc.DrawEllipse(SceneFrame.Fill(Colors.Black, 0.35), null, new Point(f.W / 2, 212), 34 - bounce, 6);
        f.Logo(f.W / 2, 168 - bounce, 82 * f.Pop(0.35, 0.45));

        if ((int)(f.T * 2.4) % 2 == 0 || f.Progress >= 1)
        {
            f.Tracked("PRESS START", SceneFrame.Mono, 14, SceneFrame.Fill(Colors.White), f.W / 2, 232, 3, 0.5, FontWeight.Bold);
        }

        f.Box(SceneFrame.Fill(Colors.Black, 0.75), 0, f.H - 56, f.W, 56);
        f.Write("LOADING", SceneFrame.Mono, 10, SceneFrame.Fill(yellow), 18, f.H - 45, 0, FontWeight.Bold);
        for (int i = 0; i < 20; i++)
        {
            bool lit = f.Progress * 20 >= i + 0.5;
            f.Box(SceneFrame.Fill(lit ? (i < 13 ? cyan : f.Accent) : Colors.White, lit ? 1 : 0.14), 80 + (i * 19), f.H - 45, 15, 11);
        }

        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Mono, 10, SceneFrame.Fill(Colors.White, 0.85), 18, f.H - 23);
        f.Write("HI-SCORE " + f.Version.Replace("Paperbunkr ", string.Empty), SceneFrame.Mono, 10, SceneFrame.Fill(f.Accent), f.W - 18, f.H - 23, 1);
    }
}

public sealed class TerminalScene : SplashScene
{
    private const string Glyphs = "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿ0123456789";

    public override void Draw(SceneFrame f)
    {
        for (int column = 0; column < 30; column++)
        {
            double speed = 40 + (SceneFrame.Noise(column, 1) * 90);
            double head = ((f.T * speed) + (SceneFrame.Noise(column, 2) * 500)) % (f.H + 150);
            for (int i = 0; i < 9; i++)
            {
                double y = head - (i * 14);
                if (y < -14 || y > f.H)
                {
                    continue;
                }

                int glyph = (int)(SceneFrame.Noise((column * 31) + i, (int)(f.T * 6)) * Glyphs.Length) % Glyphs.Length;
                f.Write(Glyphs[glyph].ToString(), SceneFrame.Mono, 11, SceneFrame.Fill(i == 0 ? f.Ink : f.Accent, i == 0 ? 0.7 : 0.34 - (i * 0.035)), column * 16.5, y);
            }
        }

        double open = f.In(0, 0.35);
        double wh = 276 * open;
        double wy = (f.H / 2) - (wh / 2);
        f.Box(SceneFrame.Fill(f.Surface, 0.94), 36, wy, f.W - 72, wh, 4, SceneFrame.Line(f.Accent, 1.4));
        if (open < 0.98)
        {
            return;
        }

        f.Box(SceneFrame.Fill(f.Accent, 0.18), 37, wy + 1, f.W - 74, 20);
        f.Write("bunker@localhost: ~", SceneFrame.Mono, 10, SceneFrame.Fill(f.Accent), 48, wy + 4);
        f.Write("● ● ●", SceneFrame.Mono, 8, SceneFrame.Fill(f.Accent, 0.7), f.W - 48, wy + 5, 1);
        f.Logo(92, wy + 72, 66, f.In(0.4, 0.3));

        double decode = Math.Clamp((f.T - 0.4) / 0.8, 0, 1);
        for (int i = 0; i < SceneFrame.Name.Length; i++)
        {
            bool locked = decode * SceneFrame.Name.Length >= i + 0.99;
            char c = locked ? SceneFrame.Name[i] : Glyphs[(int)(SceneFrame.Noise(i, (int)(f.T * 14)) * Glyphs.Length) % Glyphs.Length];
            f.Write(c.ToString(), SceneFrame.Mono, 32, SceneFrame.Fill(locked ? f.Ink : f.Accent), 147 + (i * 27), wy + 46, 0.5, FontWeight.Bold);
        }

        f.Write("# " + SceneFrame.Tagline, SceneFrame.Mono, 11, SceneFrame.Fill(f.Accent, 0.85), 136, wy + 92);
        string[] log = { "> mount /library ............ ok", "> index covers .............. ok", "> " + SceneFrame.Clip(f.Status, 40) };
        for (int i = 0; i < log.Length; i++)
        {
            f.Write(log[i], SceneFrame.Mono, 11, SceneFrame.Fill(i == 2 ? f.Ink : f.Accent, f.In(0.6 + (i * 0.2), 0.1)), 52, wy + 132 + (i * 20));
        }

        int filled = (int)Math.Round(f.Progress * 30);
        f.Write("[" + new string('#', filled) + new string('·', 30 - filled) + "] " + (int)Math.Round(f.Progress * 100) + "%", SceneFrame.Mono, 12, SceneFrame.Fill(f.Accent), 52, wy + 204);
        if ((int)(f.T * 2) % 2 == 0)
        {
            f.Box(SceneFrame.Fill(f.Accent), 52, wy + 234, 8, 15);
        }

        f.Write(f.Version, SceneFrame.Mono, 9, SceneFrame.Fill(f.Accent, 0.6), f.W - 48, wy + 236, 1);
    }
}

public sealed class NeonStreetScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var cyan = Color.FromRgb(65, 228, 255);
        var pink = f.Accent;
        double street = 252;
        f.Box(SceneFrame.Vertical((Color.FromRgb(12, 8, 30), 0), (Color.FromRgb(42, 16, 58), 1)), 0, 0, f.W, f.H);
        for (int i = 0; i < 13; i++)
        {
            double width = 30 + (SceneFrame.Noise(i, 1) * 24);
            double height = 60 + (SceneFrame.Noise(i, 2) * 120);
            double x = i * 38;
            f.Box(SceneFrame.Fill(Colors.Black, 0.55), x, street - height, width, height);
            for (double wy = street - height + 8; wy < street - 10; wy += 14)
            {
                for (double wx = x + 5; wx < x + width - 6; wx += 10)
                {
                    if (SceneFrame.Noise((int)(wx * 3) + (int)wy, 7) > 0.68)
                    {
                        f.Box(SceneFrame.Fill(i % 2 == 0 ? cyan : pink, 0.35), wx, wy, 4, 6);
                    }
                }
            }
        }

        double frame = f.In(0.15, 0.5);
        f.Box(null, 70, 46, 190, 178, 26, SceneFrame.Line(cyan, 10, 0.16 * frame));
        f.Box(SceneFrame.Fill(Colors.Black, 0.6), 70, 46, 190, 178, 26, SceneFrame.Line(cyan, 2.5, frame));
        f.Logo(165, 126, 112, f.In(0.45, 0.35));
        f.Write("コミック書庫", SceneFrame.Sans, 18, SceneFrame.Fill(cyan, f.In(0.7, 0.3)), 165, 188, 0.5, FontWeight.Bold);

        f.Box(SceneFrame.Fill(Colors.Black, 0.6), 0, street, f.W, f.H - street);
        for (int i = 0; i < 26; i++)
        {
            double x = SceneFrame.Noise(i, 11) * (f.W - 30);
            double y = street + 4 + (SceneFrame.Noise(i, 12) * 36);
            double width = 14 + (SceneFrame.Noise(i, 13) * 46) + (Math.Sin((f.T * 2.4) + i) * 6);
            f.Box(SceneFrame.Fill(i % 2 == 0 ? pink : cyan, 0.2), x, y, width, 1.5);
        }

        for (int i = 0; i < 46; i++)
        {
            double x = SceneFrame.Noise(i, 15) * f.W;
            double y = ((SceneFrame.Noise(i, 16) * f.H) + (f.T * 260)) % f.H;
            f.Stroke(SceneFrame.Line(cyan, 0.8, 0.22), x, y, x - 3, y + 12);
        }

        f.Box(SceneFrame.Fill(Colors.Black, 0.7), f.W - 78, 8, 54, 288, 8, SceneFrame.Line(cyan, 2, f.In(0.1, 0.3)));
        for (int i = 0; i < SceneFrame.Name.Length; i++)
        {
            bool on = f.T > 0.25 + (i * 0.07) && !(i == 6 && SceneFrame.Frac(f.T * 0.7) > 0.93);
            double y = 15 + (i * 27);
            if (on)
            {
                f.Outlined(SceneFrame.Name[i].ToString(), SceneFrame.Bebas, 30, null, SceneFrame.Line(pink, 7, 0.28), f.W - 51, y, 0.5);
                f.Outlined(SceneFrame.Name[i].ToString(), SceneFrame.Bebas, 30, SceneFrame.Fill(Colors.White), SceneFrame.Line(pink, 1.4), f.W - 51, y, 0.5);
            }
            else
            {
                f.Write(SceneFrame.Name[i].ToString(), SceneFrame.Bebas, 30, SceneFrame.Fill(Colors.White, 0.12), f.W - 51, y, 0.5);
            }
        }

        f.Stroke(SceneFrame.Line(Colors.White, 2, 0.25), 30, f.H - 40, 370, f.H - 40);
        f.Stroke(SceneFrame.Line(pink, 2.5), 30, f.H - 40, 30 + (340 * f.Progress), f.H - 40);
        for (int i = 0; i < 6; i++)
        {
            bool passed = f.Progress >= (i / 5.0) - 0.001;
            f.Dot(SceneFrame.Fill(passed ? pink : Colors.Black), 30 + (i * 68), f.H - 40, 4.5, SceneFrame.Line(passed ? pink : Colors.White, 1.5, passed ? 1 : 0.4));
        }

        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Sans, 11, SceneFrame.Fill(Colors.White), 26, f.H - 28);
        f.Write(f.Version, SceneFrame.Sans, 10, SceneFrame.Fill(Colors.White, 0.7), 376, f.H - 28, 1);
    }
}

public sealed class MarqueeScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var gold = Color.FromRgb(255, 201, 92);
        var cream = Color.FromRgb(255, 244, 222);
        var black = Color.FromRgb(32, 16, 28);
        f.Box(SceneFrame.Vertical((Color.FromRgb(46, 24, 72), 0), (Color.FromRgb(190, 66, 92), 0.62), (Color.FromRgb(246, 146, 70), 1)), 0, 0, f.W, f.H);

        foreach (int side in new[] { -1, 1 })
        {
            double baseX = side < 0 ? 34 : f.W - 34;
            double sway = Math.Sin((f.T * 1.1) + side) * 2.5;
            double tx = baseX - (side * 10) + sway;
            f.Stroke(SceneFrame.Line(black, 6), baseX, f.H, tx, 92);
            for (int i = 0; i < 7; i++)
            {
                double a = Math.PI + (i * Math.PI / 6);
                f.Poly(SceneFrame.Fill(black), null, new Point(tx, 92), new Point(tx + (Math.Cos(a) * 30), 92 + (Math.Sin(a) * 26)), new Point(tx + (Math.Cos(a) * 52), 98 + (Math.Sin(a) * 18)));
            }
        }

        f.Logo(f.W / 2, 50, 80 * f.Pop(0.1, 0.45));

        double y = 104 - ((1 - f.Pop(0.2, 0.55)) * 220);
        f.Stroke(SceneFrame.Line(black, 3), 150, 0, 150, y);
        f.Stroke(SceneFrame.Line(black, 3), f.W - 150, 0, f.W - 150, y);
        f.Box(SceneFrame.Fill(cream), 70, y, f.W - 140, 116, 8, SceneFrame.Line(black, 5));
        f.Write("NOW SHOWING", SceneFrame.Bebas, 16, SceneFrame.Fill(Color.FromRgb(178, 52, 80)), f.W / 2, y + 10, 0.5);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 50, SceneFrame.Fill(black), f.W / 2, y + 26, 0.5);
        f.Stroke(SceneFrame.Line(black, 1, 0.4), 90, y + 92, f.W - 90, y + 92);
        f.Write(SceneFrame.Tagline, SceneFrame.Sans, 11, SceneFrame.Fill(black), f.W / 2, y + 95, 0.5, FontWeight.SemiBold);

        const int across = 17;
        for (int i = 0; i < (across * 2) + 8; i++)
        {
            bool vertical = i >= across * 2;
            double bx = vertical ? (i % 2 == 0 ? 62 : f.W - 62) : 70 + ((i % across) * ((f.W - 140) / (across - 1)));
            double by = vertical ? y + 16 + ((i - (across * 2)) / 2 * 28) : y + (i < across ? -8 : 124);
            bool lit = (i + (int)(f.T * 8)) % 3 != 0;
            f.Dot(SceneFrame.Fill(gold, lit ? 0.3 : 0), bx, by, 6);
            f.Dot(SceneFrame.Fill(lit ? gold : black), bx, by, 3.2);
        }

        using (f.Turn(f.W / 2, 270, -2, f.Pop(0.6, 0.4)))
        {
            f.Box(SceneFrame.Fill(gold), 96, 244, f.W - 192, 56, 4);
            for (int i = 0; i < 6; i++)
            {
                f.Dot(SceneFrame.Fill(Color.FromRgb(225, 110, 78)), 96, 249 + (i * 9), 3);
                f.Dot(SceneFrame.Fill(Color.FromRgb(225, 110, 78)), f.W - 96, 249 + (i * 9), 3);
            }

            f.Write("ADMIT ONE  ·  " + f.Version.ToUpperInvariant(), SceneFrame.Bebas, 14, SceneFrame.Fill(black), f.W / 2, 249, 0.5);
            f.Box(SceneFrame.Fill(black, 0.2), 122, 270, f.W - 244, 4, 2);
            f.Box(SceneFrame.Fill(black), 122, 270, (f.W - 244) * f.Progress, 4, 2);
            f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Sans, 10, SceneFrame.Fill(black), f.W / 2, 280, 0.5);
        }
    }
}

public sealed class DraftingScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var line = f.Ink;
        for (double x = 0; x < f.W; x += 16)
        {
            f.Stroke(SceneFrame.Line(line, 0.5, x % 80 == 0 ? 0.2 : 0.08), x, 0, x, f.H);
        }

        for (double y = 0; y < f.H; y += 16)
        {
            f.Stroke(SceneFrame.Line(line, 0.5, y % 80 == 0 ? 0.2 : 0.08), 0, y, f.W, y);
        }

        f.Box(null, 10, 10, f.W - 20, f.H - 20, 0, SceneFrame.Line(line, 1.4, 0.7));

        var c = new Point(122, 128);
        double arc = f.In(0, 0.8);
        foreach (var (radius, alpha) in new[] { (82.0, 0.85), (58.0, 0.4) })
        {
            var points = new Point[73];
            for (int i = 0; i < points.Length; i++)
            {
                double a = (-Math.PI / 2) + (i * Math.PI * 2 / 72);
                points[i] = new Point(c.X + (Math.Cos(a) * radius), c.Y + (Math.Sin(a) * radius));
            }

            f.Trace(SceneFrame.Line(line, 1, alpha), points, arc);
        }

        f.Trace(SceneFrame.Line(line, 0.8, 0.5), new[] { new Point(c.X - 102, c.Y), new Point(c.X + 102, c.Y) }, arc);
        f.Trace(SceneFrame.Line(line, 0.8, 0.5), new[] { new Point(c.X, c.Y - 104), new Point(c.X, c.Y + 104) }, arc);
        f.Logo(c.X, c.Y, 112, f.In(0.5, 0.4));

        var warn = SceneFrame.Line(f.Accent, 1.2);
        double dim = f.In(0.45, 0.4);
        f.Trace(warn, new[] { new Point(c.X - 82, c.Y + 124), new Point(c.X + 82, c.Y + 124) }, dim);
        f.Trace(warn, new[] { new Point(c.X - 82, c.Y + 96), new Point(c.X - 82, c.Y + 130) }, dim);
        f.Trace(warn, new[] { new Point(c.X + 82, c.Y + 96), new Point(c.X + 82, c.Y + 130) }, dim);
        f.Write("⌀ 164", SceneFrame.Mono, 10, SceneFrame.Fill(f.Accent, dim), c.X, c.Y + 108, 0.5);
        f.Trace(warn, new[] { new Point(c.X + 48, c.Y - 40), new Point(c.X + 104, c.Y - 88), new Point(c.X + 196, c.Y - 88) }, f.In(0.6, 0.4));
        f.Write("A — EMBLEM, ISOMETRIC", SceneFrame.Mono, 10, SceneFrame.Fill(f.Accent, f.In(0.85, 0.2)), c.X + 108, c.Y - 104);

        double bx = 224 + ((1 - f.In(0.55, 0.5)) * 280);
        double bw = f.W - 234;
        f.Box(SceneFrame.Fill(f.Surface), bx, 156, bw, f.H - 166, 0, SceneFrame.Line(line, 1.4));
        foreach (double y in new[] { 222.0, 250.0, 278.0 })
        {
            f.Stroke(SceneFrame.Line(line, 1, 0.7), bx, y, bx + bw, y);
        }

        f.Write(SceneFrame.Name, SceneFrame.Bebas, 44, SceneFrame.Fill(line), bx + 12, 160);
        f.Write(SceneFrame.Tagline.ToUpperInvariant(), SceneFrame.Mono, 9, SceneFrame.Fill(line, 0.8), bx + 13, 207);
        f.Write("DRAWN: YOU", SceneFrame.Mono, 9, SceneFrame.Fill(line, 0.8), bx + 12, 231);
        f.Write("REV " + f.Version.Replace("Paperbunkr ", string.Empty), SceneFrame.Mono, 9, SceneFrame.Fill(line, 0.8), bx + bw - 12, 231, 1);
        f.Write(SceneFrame.Clip(f.Status, 32), SceneFrame.Mono, 9, SceneFrame.Fill(line), bx + 12, 259);
        f.Write((int)Math.Round(f.Progress * 100) + "% BUILT", SceneFrame.Mono, 9, SceneFrame.Fill(f.Accent), bx + 14, 281);
        f.Stroke(SceneFrame.Line(f.Accent, 3), bx + 14, 297, bx + 14 + (212 * f.Progress), 297);
        for (int i = 0; i <= 20; i++)
        {
            f.Stroke(SceneFrame.Line(line, 1, 0.6), bx + 14 + (i * 10.6), 314, bx + 14 + (i * 10.6), i % 5 == 0 ? 302 : 308);
        }
    }
}

public sealed class GlassBloomScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var center = new Point(f.W / 2, 108);
        double bloom = f.In(0, 1.1);
        for (int i = 0; i < 10; i++)
        {
            var color = SceneFrame.Mix(f.Accent, i % 2 == 0 ? Color.FromRgb(120, 200, 255) : Color.FromRgb(150, 110, 255), 0.55);
            using (f.Turn(center.X, center.Y, (i * 36) + (f.T * 5), 0.4 + (0.6 * bloom)))
            {
                f.Dc.DrawEllipse(SceneFrame.Fill(color, 0.17 * bloom), SceneFrame.Line(color, 1, 0.28 * bloom), new Point(center.X + 46, center.Y), 64, 29);
            }
        }

        double tile = f.Pop(0.2, 0.55);
        double size = 118 * tile;
        f.Box(SceneFrame.Fill(f.IsLight ? Colors.White : Colors.Black, 0.55), center.X - (size / 2), center.Y - (size / 2), size, size, 26, SceneFrame.Line(f.IsLight ? Colors.White : Colors.Gray, 1.5, 0.8));
        f.Logo(center.X, center.Y, 88 * tile);

        double up = f.In(0.4, 0.5);
        using (f.Dc.PushOpacity(up))
        {
            double rise = (1 - up) * 16;
            f.Write("Paperbunkr", SceneFrame.Sans, 36, SceneFrame.Fill(f.Ink), f.W / 2, 184 + rise, 0.5, FontWeight.SemiBold);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 13, SceneFrame.Fill(f.Muted), f.W / 2, 230 + rise, 0.5);
        }

        for (int i = 0; i < 6; i++)
        {
            double phase = SceneFrame.Frac((f.T * 0.55) - (i * 0.07));
            double eased = phase < 0.5 ? 4 * phase * phase * phase : 1 - (Math.Pow((-2 * phase) + 2, 3) / 2);
            double a = (eased * Math.PI * 2) - (Math.PI / 2);
            f.Dot(SceneFrame.Fill(f.Accent), (f.W / 2) + (Math.Cos(a) * 14), 274 + (Math.Sin(a) * 14), 2.4);
        }

        f.Write(SceneFrame.Clip(f.Status, 40), SceneFrame.Sans, 11, SceneFrame.Fill(f.Muted), f.W / 2, 297, 0.5);
        f.Box(SceneFrame.Fill(f.Accent), 0, f.H - 3, f.W * f.Progress, 3);
        f.Write(f.Version, SceneFrame.Sans, 9, SceneFrame.Fill(f.Muted), f.W - 12, f.H - 18, 1);
    }
}
