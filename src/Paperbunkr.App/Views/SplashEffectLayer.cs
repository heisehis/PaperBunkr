using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

public sealed class SplashEffectLayer : Control
{
    public const string DotsEffect = "dots";

    private const string Glyphs = "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿ0123456789PAPERBUNKR";
    private const double StaticSeconds = 3;

    private double _startSeconds;
    private double _nowSeconds;
    private bool _running;
    private bool _static;
    private Color _accent = Colors.Orange;
    private Color _ink = Colors.White;
    private string _effect = DotsEffect;

    public SplashEffectLayer()
    {
        IsHitTestVisible = false;
    }

    public string Effect
    {
        get => _effect;
        set
        {
            _effect = string.IsNullOrEmpty(value) ? DotsEffect : value;
            InvalidateVisual();
        }
    }

    public Color Accent
    {
        get => _accent;
        set => _accent = value;
    }

    public Color Ink
    {
        get => _ink;
        set => _ink = value;
    }

    public bool IsRunning => _running;

    public bool IsActiveEffect => _effect != DotsEffect;

    public void Start()
    {
        if (_running || !IsActiveEffect || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        _running = true;
        _startSeconds = double.NaN;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    public void Stop() => _running = false;

    public void ShowStatic()
    {
        _static = IsActiveEffect;
        _nowSeconds = StaticSeconds;
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _running = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnFrame(TimeSpan timestamp)
    {
        if (!_running)
        {
            return;
        }

        if (double.IsNaN(_startSeconds))
        {
            _startSeconds = timestamp.TotalSeconds;
        }

        _nowSeconds = timestamp.TotalSeconds - _startSeconds;
        InvalidateVisual();

        if (TopLevel.GetTopLevel(this) is { } topLevel)
        {
            topLevel.RequestAnimationFrame(OnFrame);
        }
        else
        {
            _running = false;
        }
    }

    private static double Frac(double v) => v - Math.Floor(v);

    private IBrush Tint(Color color, byte alpha) => new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));

    public override void Render(DrawingContext context)
    {
        if ((!_running && !_static) || !IsActiveEffect || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        double w = Bounds.Width;
        double h = Bounds.Height;
        double t = _nowSeconds;
        double cx = w * 0.27;
        double cy = h * 0.46;

        switch (_effect)
        {
            case "ticker":
            {
                var dot = Tint(_ink, 0x14);
                for (double y = 8; y < h; y += 8)
                {
                    for (double x = ((int)(y / 8) % 2) * 4; x < w; x += 8)
                    {
                        double s = 1 + 1.6 * (0.5 + 0.5 * Math.Sin(x * 0.03 + y * 0.02 - t * 0.8));
                        context.DrawEllipse(dot, null, new Point(x, y), s * 0.6, s * 0.6);
                    }
                }

                const string line = "EXTRA!  2,860 FILES INDEXED  ·  THE LIBRARY OPENS  ·  ";
                var text = new FormattedText(line, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Georgia", FontStyle.Italic), 11, Tint(_ink, 0x55));
                double width = Math.Max(1, text.Width);
                double offset = -(t * 28 % width);
                for (int i = 0; i < 4 && offset + i * width < w; i++)
                {
                    context.DrawText(text, new Point(offset + i * width, h - 44));
                }

                var rule = new Pen(Tint(_ink, 0x55), 1);
                context.DrawLine(rule, new Point(0, h - 50), new Point(w, h - 50));
                context.DrawLine(rule, new Point(0, h - 28), new Point(w, h - 28));
                break;
            }

            case "arcade":
            {
                for (int i = 0; i < 46; i++)
                {
                    double x = Math.Floor(Frac(i * 0.618) * w / 4) * 4;
                    double y = Math.Floor(Frac(i * 0.754) * (h - 100) / 4) * 4;
                    double tw = 0.5 + 0.5 * Math.Sin(t * 3 + i);
                    context.FillRectangle(Tint(_accent, (byte)(0x30 + 0x90 * tw)), new Rect(x, y, i % 5 == 0 ? 4 : 2, i % 5 == 0 ? 4 : 2));
                }

                double sy = (t * 90) % (h + 40) - 20;
                var sweep = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.FromArgb(0, _accent.R, _accent.G, _accent.B), 0), new GradientStop(Color.FromArgb(0x30, _accent.R, _accent.G, _accent.B), 0.5), new GradientStop(Color.FromArgb(0, _accent.R, _accent.G, _accent.B), 1) },
                };
                context.FillRectangle(sweep, new Rect(0, sy - 14, w, 28));

                var pen = new Pen(Tint(_accent, 0x50), 1);
                double horizon = h - 80;
                for (int j = 0; j < 8; j++)
                {
                    double y = horizon + Math.Pow((j + Frac(t * 0.6)) / 8, 2) * 80;
                    context.DrawLine(pen, new Point(0, y), new Point(w, y));
                }

                for (int k = -8; k <= 8; k++)
                {
                    context.DrawLine(pen, new Point(w / 2 + k * 8, horizon), new Point(w / 2 + k * 52, h));
                }

                break;
            }

            case "compass":
            {
                var grid = new Pen(Tint(_ink, 0x20), 1);
                for (double x = 0; x < w; x += 24)
                {
                    context.DrawLine(grid, new Point(x + 0.5, 0), new Point(x + 0.5, h));
                }

                for (double y = 0; y < h; y += 24)
                {
                    context.DrawLine(grid, new Point(0, y + 0.5), new Point(w, y + 0.5));
                }

                double p = Frac(t * 0.18);
                double r = 86;
                var arc = new PathGeometry();
                var figure = new PathFigure { StartPoint = new Point(cx, cy - r), IsClosed = false };
                double sweepAngle = p * Math.PI * 2;
                if (sweepAngle > 0.01)
                {
                    var end = new Point(cx + r * Math.Sin(sweepAngle), cy - r * Math.Cos(sweepAngle));
                    figure.Segments!.Add(new ArcSegment { Point = end, Size = new Size(r, r), SweepDirection = SweepDirection.Clockwise, IsLargeArc = sweepAngle > Math.PI });
                    arc.Figures!.Add(figure);
                    context.DrawGeometry(null, new Pen(Tint(_accent, 0xE0), 1.2), arc);
                }

                var cross = new Pen(Tint(_accent, 0x90), 1);
                context.DrawLine(cross, new Point(cx - 98, cy), new Point(cx + 98, cy));
                context.DrawLine(cross, new Point(cx, cy - 98), new Point(cx, cy + 98));
                var dim = new Pen(Tint(_ink, 0x70), 1);
                context.DrawLine(dim, new Point(16, 22), new Point(w - 16, 22));
                context.DrawLine(dim, new Point(16, 17), new Point(16, 27));
                context.DrawLine(dim, new Point(w - 16, 17), new Point(w - 16, 27));
                break;
            }

            case "rain":
            {
                var typeface = new Typeface("Cascadia Code, Consolas, monospace");
                for (double x = 6; x < w; x += 14)
                {
                    int column = (int)(x / 14);
                    double speed = 30 + (column * 37 % 50);
                    double head = ((t * speed) + (column * 53 % 300)) % (h + 160) - 40;
                    int length = 6 + column % 7;
                    for (int i = 0; i < length; i++)
                    {
                        double y = head - i * 14;
                        if (y < -14 || y > h)
                        {
                            continue;
                        }

                        int pick = (int)((column * 31 + i * 17 + (int)(t * 6) * (i == 0 ? 1 : 0)) % Glyphs.Length);
                        byte alpha = (byte)Math.Max(0x08, 0xA0 - i * 18);
                        var color = i == 0 ? Colors.White : _accent;
                        var text = new FormattedText(Glyphs[pick].ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 12, Tint(color, i == 0 ? (byte)0xD0 : alpha));
                        context.DrawText(text, new Point(x, y));
                    }
                }

                break;
            }

            case "speed":
            {
                var dot = Tint(_ink, 0x24);
                for (double y = 6; y < h; y += 7)
                {
                    for (double x = ((int)(y / 7) % 2) * 3.5; x < w; x += 7)
                    {
                        double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        double s = Math.Max(0, 1.5 - d / 170 + 0.25 * Math.Sin(t * 1.5 - d * 0.03));
                        if (s > 0.1)
                        {
                            context.DrawEllipse(dot, null, new Point(x, y), s, s);
                        }
                    }
                }

                int n = 60;
                double rot = t * 0.05;
                for (int i = 0; i < n; i++)
                {
                    double angle = rot + i / (double)n * Math.PI * 2;
                    double len = 20 + 42 * Frac(i * 0.37 + Math.Floor(t * 4) * 0.11);
                    double r0 = 72 + 24 * Frac(i * 0.61);
                    var pen = new Pen(Tint(_ink, (byte)(0x60 + 0x70 * Frac(i * 0.29))), 0.8 + 1.4 * Frac(i * 0.53));
                    context.DrawLine(pen, new Point(cx + Math.Cos(angle) * r0, cy + Math.Sin(angle) * r0), new Point(cx + Math.Cos(angle) * (r0 + len), cy + Math.Sin(angle) * (r0 + len)));
                }

                break;
            }
        }
    }
}
