using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Paperbunkr.App.Theming;

namespace Paperbunkr.App.Controls;

public sealed class AmbientLayer : Control
{
    private string _kind = PersonalityRuntime.Current.Ambient;

    public AmbientLayer()
    {
        IsHitTestVisible = false;
        PersonalityRuntime.Changed += OnPersonalityChanged;
    }

    public string Kind => _kind;

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        PersonalityRuntime.Changed -= OnPersonalityChanged;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        PersonalityRuntime.Changed -= OnPersonalityChanged;
        PersonalityRuntime.Changed += OnPersonalityChanged;
        _kind = PersonalityRuntime.Current.Ambient;
        InvalidateVisual();
    }

    private void OnPersonalityChanged(ThemePersonality personality)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _kind = personality.Ambient;
            InvalidateVisual();
        });
    }

    public override void Render(DrawingContext context)
    {
        if (_kind == "none" || Bounds.Width < 1 || Bounds.Height < 1)
        {
            return;
        }

        Color ink = this.TryFindResource("PbTextColor", ActualThemeVariant, out var found) && found is Color c ? c : Colors.White;
        Color accent = this.TryFindResource("PbAccentColor", ActualThemeVariant, out var found2) && found2 is Color a ? a : ink;
        double w = Bounds.Width;
        double h = Bounds.Height;

        IBrush Tint(Color color, byte alpha) => new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));

        switch (_kind)
        {
            case "halftone":
            {
                var brush = Tint(ink, 0x16);
                for (double y = 4; y < h; y += 8)
                {
                    double offset = ((int)(y / 8) % 2) * 4;
                    for (double x = offset; x < w; x += 8)
                    {
                        context.DrawEllipse(brush, null, new Point(x, y), 1.1, 1.1);
                    }
                }

                break;
            }

            case "scanlines":
            {
                var brush = Tint(ink, 0x0C);
                for (double y = 0; y < h; y += 3)
                {
                    context.FillRectangle(brush, new Rect(0, y, w, 1));
                }

                break;
            }

            case "grid":
            {
                var pen = new Pen(Tint(ink, 0x12), 1);
                for (double x = 0; x < w; x += 24)
                {
                    context.DrawLine(pen, new Point(x + 0.5, 0), new Point(x + 0.5, h));
                }

                for (double y = 0; y < h; y += 24)
                {
                    context.DrawLine(pen, new Point(0, y + 0.5), new Point(w, y + 0.5));
                }

                break;
            }

            case "grain":
            {
                var brush = Tint(ink, 0x0E);
                uint seed = 2463534242;
                int count = (int)Math.Min(6000, w * h / 220);
                for (int i = 0; i < count; i++)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double x = seed % (uint)Math.Max(1, (int)w);
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double y = seed % (uint)Math.Max(1, (int)h);
                    context.FillRectangle(brush, new Rect(x, y, 1.2, 1.2));
                }

                break;
            }

            case "dots":
            {
                var brush = Tint(accent, 0x14);
                for (double y = 14; y < h; y += 28)
                {
                    for (double x = ((int)(y / 28) % 2) * 14 + 7; x < w; x += 28)
                    {
                        context.DrawEllipse(brush, null, new Point(x, y), 1.6, 1.6);
                    }
                }

                break;
            }

            case "rain":
            {
                const string glyphs = "ｱｲｳｴｵｶｷｸｹｺ0123456789PAPERBUNKR";
                var typeface = new Typeface("Cascadia Code, Consolas, monospace");
                uint seed = 88172645;
                for (double x = 6; x < w; x += 16)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double top = seed % (uint)Math.Max(1, (int)h);
                    int length = 4 + (int)(seed % 9);
                    for (int i = 0; i < length; i++)
                    {
                        double y = top - i * 14;
                        if (y < -14 || y > h)
                        {
                            continue;
                        }

                        seed ^= seed << 13;
                        seed ^= seed >> 17;
                        seed ^= seed << 5;
                        string glyph = glyphs[(int)(seed % (uint)glyphs.Length)].ToString();
                        byte alpha = (byte)Math.Max(0x04, 0x30 - i * 5);
                        var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 12, Tint(accent, alpha));
                        context.DrawText(text, new Point(x, y));
                    }
                }

                break;
            }
            case "snow":
            {
                var soft = Tint(ink, 0x22);
                var faint = Tint(ink, 0x12);
                uint seed = 362436069;
                int count = (int)Math.Min(260, w * h / 5200);
                for (int i = 0; i < count; i++)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double x = seed % (uint)Math.Max(1, (int)w);
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double y = seed % (uint)Math.Max(1, (int)h);
                    bool big = (seed & 3) == 0;
                    context.DrawEllipse(big ? soft : faint, null, new Point(x, y), big ? 2.4 : 1.3, big ? 2.4 : 1.3);
                }

                break;
            }

            case "aurora":
            {
                for (int band = 0; band < 3; band++)
                {
                    double x0 = w * (0.12 + band * 0.31);
                    double bandWidth = w * 0.34;
                    var gradient = new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                        GradientStops =
                        {
                            new GradientStop(Color.FromArgb(band == 1 ? (byte)0x26 : (byte)0x1A, accent.R, accent.G, accent.B), 0),
                            new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 0.55),
                        },
                    };
                    context.FillRectangle(gradient, new Rect(x0, 0, bandWidth, h * 0.6));
                }

                break;
            }

            case "dust":
            {
                var warm = Tint(accent, 0x12);
                var streak = Tint(ink, 0x0A);
                uint seed = 123456789;
                int count = (int)Math.Min(5000, w * h / 260);
                for (int i = 0; i < count; i++)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double x = seed % (uint)Math.Max(1, (int)w);
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double y = seed % (uint)Math.Max(1, (int)h);
                    context.FillRectangle(warm, new Rect(x, y, 1.4, 1.4));
                }

                for (double y = 30; y < h; y += 46)
                {
                    context.FillRectangle(streak, new Rect(0, y, w, 1));
                }

                break;
            }

            case "rays":
            {
                var origin = new Point(w * 0.08, h * 1.05);
                for (int i = 0; i < 14; i++)
                {
                    double angle = -Math.PI * (0.08 + i * 0.05);
                    double length = Math.Max(w, h) * 1.6;
                    double spread = 0.018;
                    var rayLeft = new Point(origin.X + Math.Cos(angle - spread) * length, origin.Y + Math.Sin(angle - spread) * length);
                    var rayRight = new Point(origin.X + Math.Cos(angle + spread) * length, origin.Y + Math.Sin(angle + spread) * length);
                    var geometry = new StreamGeometry();
                    using (var g = geometry.Open())
                    {
                        g.BeginFigure(origin, true);
                        g.LineTo(rayLeft);
                        g.LineTo(rayRight);
                        g.EndFigure(true);
                    }

                    context.DrawGeometry(Tint(accent, (byte)(i % 2 == 0 ? 0x1C : 0x10)), null, geometry);
                }

                break;
            }

            case "drizzle":
            {
                var pen = new Pen(Tint(accent, 0x16), 1);
                uint seed = 777777;
                int count = (int)Math.Min(300, w * h / 4200);
                for (int i = 0; i < count; i++)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double x = seed % (uint)Math.Max(1, (int)w);
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    double y = seed % (uint)Math.Max(1, (int)h);
                    double length = 10 + seed % 14;
                    context.DrawLine(pen, new Point(x, y), new Point(x - length * 0.25, y + length));
                }

                break;
            }
        }
    }
}
