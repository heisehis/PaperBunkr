using System;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Splash;

public sealed class ShelfScene : SplashScene
{
    public override void Draw(SceneFrame f)
    {
        var paper = Color.FromRgb(236, 228, 212);
        var shades = new[] { f.Accent, SceneFrame.Mix(f.Accent, f.Surface, 0.45), paper, SceneFrame.Mix(f.Accent, Colors.Black, 0.4), SceneFrame.Mix(f.Surface, f.Ink, 0.4) };
        double[] boards = { 196, 354 };
        for (int row = 0; row < boards.Length; row++)
        {
            double x = 22;
            for (int i = 0; x < f.W - 40; i++)
            {
                int seed = (row * 40) + i;
                double width = 12 + Math.Floor(SceneFrame.Noise(seed, 1) * 14);
                double height = row == 0 ? 78 + (SceneFrame.Noise(seed, 2) * 44) : 48 + (SceneFrame.Noise(seed, 2) * 24);
                double up = f.Pop(0.05 + (i * 0.025) + (row * 0.2), 0.5);
                if (row == 0 && x + width > 150 && x < f.W - 150)
                {
                    x += width + 3;
                    continue;
                }

                double y = boards[row] - height + ((1 - up) * 46);
                var shade = shades[(int)(SceneFrame.Noise(seed, 3) * shades.Length) % shades.Length];
                using (f.Dc.PushOpacity(Math.Clamp(up, 0, 1)))
                {
                    f.Box(SceneFrame.Fill(shade), x, y, width, height - ((1 - up) * 46), 2);
                    f.Box(SceneFrame.Fill(Colors.Black, 0.25), x, y + 10, width, 3);
                    f.Box(SceneFrame.Fill(Colors.White, 0.3), x, y + 17, width, 2);
                }

                x += width + 3;
            }

            f.Box(SceneFrame.Fill(SceneFrame.Mix(f.Surface, f.Ink, 0.28)), 14, boards[row], f.W - 28, 8, 2);
        }

        f.Logo(f.W / 2, 112, 140 * f.Pop(0.25, 0.5));
        using (f.Dc.PushOpacity(f.In(0.5, 0.4)))
        {
            f.Write(SceneFrame.Name, SceneFrame.Anton, 56, SceneFrame.Fill(f.Ink), f.W / 2, 206, 0.5);
        }
    }
}
