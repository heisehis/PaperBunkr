using System;
using Avalonia;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Splash;

public sealed class BroadsheetScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var ink = SceneFrame.Fill(f.Ink);
        var soft = SceneFrame.Fill(f.Ink, 0.22);
        double drop = (1 - f.Pop(0, 0.55)) * -60;
        f.Write("THE PAPERBUNKR GAZETTE", SceneFrame.Serif, 10, SceneFrame.Fill(f.Muted), f.W / 2, 12, 0.5, FontWeight.SemiBold);
        f.Stroke(SceneFrame.Line(f.Ink, 1), 18, 28, f.W - 18, 28);
        f.Write(SceneFrame.Name, SceneFrame.Serif, 56, ink, f.W / 2, 27 + drop, 0.5, FontWeight.Black);
        f.Stroke(SceneFrame.Line(f.Ink, 3), 18, 94, 18 + ((f.W - 36) * f.In(0.15, 0.5)), 94);
        f.Stroke(SceneFrame.Line(f.Ink, 1), 18, 99, 18 + ((f.W - 36) * f.In(0.2, 0.5)), 99);
        f.Write("VOL. I  ·  " + f.Version.ToUpperInvariant() + "  ·  PRICE: ONE GOOD SHELF", SceneFrame.Serif, 9, SceneFrame.Fill(f.Muted), f.W / 2, 104, 0.5);
        f.Stroke(SceneFrame.Line(f.Ink, 1), 18, 119, f.W - 18, 119);

        double photo = f.In(0.3, 0.45);
        f.Box(null, 26, 132, 142, 142, 0, SceneFrame.Line(f.Ink, 1.5, photo));
        for (double y = 138; y < 270; y += 6)
        {
            for (double x = 32; x < 164; x += 6)
            {
                double d = Math.Sqrt(((x - 97) * (x - 97)) + ((y - 203) * (y - 203))) / 95;
                f.Dot(SceneFrame.Fill(f.Ink, 0.3 * photo), x, y, Math.Max(0.2, 2.2 * d));
            }
        }

        f.Logo(97, 203, 112, photo);
        f.Write("Fig. 1: the archive, photographed today", SceneFrame.Serif, 8, SceneFrame.Fill(f.Muted), 26, 277, 0, FontWeight.Normal, FontStyle.Italic);

        using (f.Dc.PushOpacity(f.In(0.45, 0.4)))
        {
            f.Write("THE LIBRARY", SceneFrame.Serif, 24, ink, 184, 128, 0, FontWeight.Black);
            f.Write("OPENS TODAY", SceneFrame.Serif, 24, ink, 184, 154, 0, FontWeight.Black);
            f.Write(SceneFrame.Tagline + ".", SceneFrame.Serif, 12, SceneFrame.Fill(f.Accent), 184, 186, 0, FontWeight.SemiBold, FontStyle.Italic);
        }

        for (int column = 0; column < 2; column++)
        {
            double x = 184 + (column * 138);
            double typed = f.In(0.55 + (column * 0.25), 0.9) * 9;
            for (int line = 0; line < 9; line++)
            {
                double part = Math.Clamp(typed - line, 0, 1);
                f.Box(soft, x, 210 + (line * 8), (112 + (SceneFrame.Noise(line, column) * 14)) * part, 3);
            }
        }

        f.Box(ink, 0, f.H - 36, f.W, 36);
        var paper = SceneFrame.Fill(f.Surface);
        f.Write("PRINTING", SceneFrame.Serif, 10, paper, 18, f.H - 25, 0, FontWeight.Black);
        f.Box(SceneFrame.Fill(f.Surface, 0.25), 92, f.H - 21, 150, 5);
        f.Box(paper, 92, f.H - 21, 150 * f.Progress, 5);
        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Serif, 10, paper, f.W - 18, f.H - 25, 1, FontWeight.Normal, FontStyle.Italic);
    }
}

public sealed class ParcelScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var dark = SceneFrame.Mix(f.Surface, f.IsLight ? Color.FromRgb(72, 45, 18) : Colors.Black, 0.45);
        for (int i = 0; i < 420; i++)
        {
            double x = SceneFrame.Noise(i, 1) * f.W;
            double y = SceneFrame.Noise(i, 2) * f.H;
            f.Stroke(SceneFrame.Line(dark, 0.6, 0.35), x, y, x + 3 + (SceneFrame.Noise(i, 3) * 6), y + (SceneFrame.Noise(i, 4) * 2));
        }

        var twine = SceneFrame.Line(f.Ink, 2.4, 0.75);
        double tie = f.In(0, 0.5);
        f.Stroke(twine, 0, 58, f.W * tie, 74);
        f.Stroke(twine, 0, 62, f.W * tie, 78);
        f.Stroke(twine, 400, 0, 388, f.H * tie);
        f.Stroke(twine, 405, 0, 393, f.H * tie);
        f.Dot(SceneFrame.Fill(f.Ink, 0.85 * tie), 394, 76, 7);
        f.Stroke(twine, 394, 76, 368, 96);
        f.Stroke(twine, 394, 76, 424, 100);

        double slap = f.Pop(0.2, 0.45);
        var paper = f.IsLight ? Color.FromRgb(253, 249, 240) : Color.FromRgb(236, 226, 205);
        var black = Color.FromRgb(38, 30, 22);
        using (f.Turn(212, 170, -3.5, 1.35 - (0.35 * slap)))
        using (f.Dc.PushOpacity(Math.Clamp(slap, 0, 1)))
        {
            f.Box(SceneFrame.Fill(Colors.Black, 0.28), 48, 92, 336, 178, 6);
            f.Box(SceneFrame.Fill(paper), 42, 84, 336, 178, 6);
            f.Box(null, 50, 92, 320, 162, 3, SceneFrame.Line(black, 1.2, 0.6));
            f.Write("SHIP TO: YOUR MACHINE", SceneFrame.Mono, 10, SceneFrame.Fill(black, 0.7), 60, 99);
            f.Stroke(SceneFrame.Line(black, 1, 0.6), 50, 118, 370, 118);
            f.Logo(100, 162, 74);
            f.Write(SceneFrame.Name, SceneFrame.Bebas, 46, SceneFrame.Fill(black), 144, 130);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 11, SceneFrame.Fill(black, 0.75), 146, 176);
            f.Stroke(SceneFrame.Line(black, 1, 0.6), 50, 204, 370, 204);
            double x = 62;
            for (int i = 0; i < 46; i++)
            {
                double width = 1 + Math.Floor(SceneFrame.Noise(i, 9) * 3);
                f.Box(SceneFrame.Fill(black), x, 212, width, 28);
                x += width + 2;
            }

            f.Write(f.Version, SceneFrame.Mono, 9, SceneFrame.Fill(black, 0.75), 60, 242);
            f.Write("CONTENTS: COMICS", SceneFrame.Mono, 9, SceneFrame.Fill(black, 0.75), 360, 214, 1);
        }

        double thunk = f.Pop(0.75, 0.3);
        if (thunk > 0)
        {
            var red = Color.FromRgb(178, 46, 30);
            using (f.Turn(326, 112, -14, 1.9 - (0.9 * thunk)))
            using (f.Dc.PushOpacity(Math.Clamp(thunk, 0, 0.88)))
            {
                f.Box(null, 268, 94, 116, 36, 4, SceneFrame.Line(red, 3));
                f.Write("HANDLE WITH", SceneFrame.Anton, 11, SceneFrame.Fill(red), 326, 97, 0.5);
                f.Write("CARE", SceneFrame.Anton, 15, SceneFrame.Fill(red), 326, 110, 0.5);
            }
        }

        for (int i = 0; i < 10; i++)
        {
            bool done = f.Progress * 10 >= i + 0.5;
            f.Box(done ? SceneFrame.Fill(f.Ink) : null, 24 + (i * 17), f.H - 36, 11, 11, 2, SceneFrame.Line(f.Ink, 1.2));
        }

        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Mono, 10, SceneFrame.Fill(f.Ink), 24, f.H - 21);
    }
}

public sealed class RisographScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var first = f.Accent;
        var second = f.IsLight ? Color.FromRgb(0, 120, 191) : Color.FromRgb(65, 215, 205);
        double off = (1 - f.In(0, 1.0)) * 46;
        double wobble = Math.Sin(f.T * 2.2) * 0.9;

        f.Dot(SceneFrame.Fill(first, 0.7), 150 - off, 128 - (off * 0.4), 92);
        f.Dot(SceneFrame.Fill(second, 0.5), 208 + off + wobble, 148 + (off * 0.4), 92);
        f.Logo(178, 136, 124, f.In(0.35, 0.4));

        using (f.Turn(318, 140, -90))
        {
            f.Write("TWO-COLOUR EDITION", SceneFrame.Sans, 10, SceneFrame.Fill(f.Muted), 318, 134, 0.5, FontWeight.Bold);
        }

        double word = f.In(0.25, 0.7);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 62, SceneFrame.Fill(second, 0.9 * word), (f.W / 2) - 3 - off - wobble, 222, 0.5);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 62, SceneFrame.Fill(first, 0.75 * word), (f.W / 2) + 3 + off + wobble, 226, 0.5);
        f.Write(SceneFrame.Name, SceneFrame.Anton, 62, SceneFrame.Fill(f.Ink, 0.9 * f.In(0.8, 0.3)), f.W / 2, 224, 0.5);
        f.Write(SceneFrame.Tagline, SceneFrame.Sans, 12, SceneFrame.Fill(f.Ink), f.W - 20, 24, 1, FontWeight.SemiBold);
        f.Write(f.Version, SceneFrame.Mono, 9, SceneFrame.Fill(f.Muted), f.W - 20, 42, 1);

        var mark = SceneFrame.Line(f.Ink, 1, 0.7);
        foreach (var (x, y) in new[] { (18.0, 18.0), (354.0, 80.0), (18.0, f.H - 56) })
        {
            f.Dot(null, x, y, 5, mark);
            f.Stroke(mark, x - 9, y, x + 9, y);
            f.Stroke(mark, x, y - 9, x, y + 9);
        }

        for (int i = 0; i < 8; i++)
        {
            double density = (i + 1) / 8.0;
            bool inked = f.Progress >= density - 0.06;
            f.Box(SceneFrame.Fill(i % 2 == 0 ? first : second, inked ? 0.35 + (0.65 * density) : 0.12), f.W - 36, 66 + (i * 19), 17, 17);
        }

        f.Write(SceneFrame.Clip(f.Status, 34), SceneFrame.Mono, 10, SceneFrame.Fill(f.Ink), 34, f.H - 22);
    }
}

public sealed class SketchScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        for (double y = 30; y < f.H; y += 22)
        {
            f.Stroke(SceneFrame.Line(f.Ink, 0.5, 0.07), 0, y, f.W, y);
        }

        double draw = f.In(0, 0.9);
        var pencil = SceneFrame.Line(f.Ink, 1.1, 0.75);
        for (int pass = 0; pass < 3; pass++)
        {
            double j = pass * 2.2;
            f.Trace(pencil, new[]
            {
                new Point(42 + j, 62 - j), new Point(192 - j, 58 + j), new Point(196 + j, 208 - j), new Point(38 - j, 212 + j), new Point(42 + j, 62 - j),
            }, (draw * 1.3) - (pass * 0.12));
        }

        for (int i = 0; i < 16; i++)
        {
            f.Trace(SceneFrame.Line(f.Ink, 0.8, 0.35), new[] { new Point(198 + (i * 1.2), 214 - (i * 9)), new Point(212 + (i * 1.2), 200 - (i * 9)) }, (draw * 2) - (i * 0.07));
        }

        f.Logo(117, 136, 122, f.In(0.35, 0.5));
        f.Trace(SceneFrame.Line(f.Accent, 1.4), new[] { new Point(150, 62), new Point(196, 30), new Point(262, 30) }, f.In(0.7, 0.4));
        f.Write("the bunker, rough no. 7", SceneFrame.Serif, 12, SceneFrame.Fill(f.Accent, f.In(0.95, 0.3)), 204, 12, 0, FontWeight.Normal, FontStyle.Italic);

        using (f.Turn(330, 130, -2))
        using (f.Dc.PushOpacity(f.In(0.45, 0.45)))
        {
            f.Outlined(SceneFrame.Name, SceneFrame.Bebas, 52, SceneFrame.Fill(f.Ink, 0.12), SceneFrame.Line(f.Ink, 1.3), 228, 92);
            f.Write(SceneFrame.Tagline, SceneFrame.Serif, 13, SceneFrame.Fill(f.Ink), 232, 150, 0, FontWeight.Normal, FontStyle.Italic);
        }

        var scribble = new Point[26];
        for (int i = 0; i < scribble.Length; i++)
        {
            scribble[i] = new Point(232 + (i * 8), 176 + ((i % 2) * 7) + (SceneFrame.Noise(i, 5) * 3));
        }

        f.Trace(SceneFrame.Line(f.Accent, 1.6), scribble, f.In(0.7, 0.6));

        f.Box(null, 42, f.H - 62, f.W - 84, 18, 1, SceneFrame.Line(f.Ink, 1.4, 0.8));
        using (f.Dc.PushClip(new Rect(42, f.H - 62, (f.W - 84) * f.Progress, 18)))
        {
            for (double x = 30; x < f.W; x += 6)
            {
                f.Stroke(SceneFrame.Line(f.Ink, 1.2, 0.8), x, f.H - 40, x + 22, f.H - 66);
            }
        }

        f.Write(SceneFrame.Clip(f.Status, 40), SceneFrame.Serif, 11, SceneFrame.Fill(f.Ink), 42, f.H - 34, 0, FontWeight.Normal, FontStyle.Italic);
        f.Write(f.Version, SceneFrame.Serif, 11, SceneFrame.Fill(f.Muted), f.W - 42, f.H - 34, 1);
    }
}

public sealed class FoldedPaperScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var sheet = Colors.White;
        var black = Color.FromRgb(36, 34, 30);
        for (int i = 2; i >= 0; i--)
        {
            double fan = f.In(0.1 + (i * 0.08), 0.6);
            using (f.Turn(150, 170, (i - 1) * 9 * fan))
            {
                f.Box(SceneFrame.Fill(Colors.Black, 0.10), 84, 82, 140, 184, 4);
                f.Box(SceneFrame.Fill(SceneFrame.Mix(sheet, f.Accent, i * 0.09)), 80, 76, 140, 184, 4);
            }
        }

        double fold = 34 * f.In(0.6, 0.4);
        f.Poly(SceneFrame.Fill(f.Accent), null, new Point(220 - fold, 76), new Point(220, 76 + fold), new Point(220 - fold, 76 + fold));
        f.Logo(150, 160, 104, f.In(0.35, 0.4));
        f.Stroke(SceneFrame.Line(black, 1, 0.2), 100, 228, 200, 228);
        f.Write("p. 1", SceneFrame.Serif, 10, SceneFrame.Fill(black, 0.6), 150, 234, 0.5);

        double flight = f.In(0.25, 1.1);
        double px = -40 + (flight * 440);
        double py = 64 - (Math.Sin(flight * Math.PI) * 38) + (Math.Sin(f.T * 1.6) * 3 * flight);
        for (int i = 1; i < 14; i++)
        {
            double back = Math.Max(0, flight - (i * 0.035));
            f.Dot(SceneFrame.Fill(f.Muted, 0.5 - (i * 0.03)), -40 + (back * 440) - 14, 64 - (Math.Sin(back * Math.PI) * 38) + 6, 1.4);
        }

        f.Poly(SceneFrame.Fill(SceneFrame.Mix(f.Surface, f.Accent, 0.55)), null, new Point(px + 30, py - 4), new Point(px - 14, py - 14), new Point(px - 2, py));
        f.Poly(SceneFrame.Fill(f.Accent), null, new Point(px + 30, py - 4), new Point(px - 2, py), new Point(px - 8, py + 14));

        using (f.Dc.PushOpacity(f.In(0.5, 0.4)))
        {
            double rise = (1 - f.In(0.5, 0.5)) * 14;
            f.Write("Paper", SceneFrame.Serif, 44, SceneFrame.Fill(f.Ink), 262, 108 + rise, 0, FontWeight.Black);
            f.Write("bunkr", SceneFrame.Serif, 44, SceneFrame.Fill(f.Accent), 262, 150 + rise, 0, FontWeight.Black);
            f.Write(SceneFrame.Tagline, SceneFrame.Sans, 12, SceneFrame.Fill(f.Muted), 264, 210 + rise);
        }

        int pages = (int)Math.Round(f.Progress * 24);
        for (int i = 0; i < 24; i++)
        {
            f.Box(SceneFrame.Fill(i < pages ? f.Accent : f.Ink, i < pages ? 1 : 0.12), 24 + (i * 8), f.H - 38, 5, 12, 1);
        }

        f.Write(SceneFrame.Clip(f.Status, 36), SceneFrame.Sans, 11, SceneFrame.Fill(f.Muted), 24, f.H - 22);
        f.Write(f.Version, SceneFrame.Sans, 10, SceneFrame.Fill(f.Muted), f.W - 20, f.H - 22, 1);
    }
}
