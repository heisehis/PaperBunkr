using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Skia;
using SkiaSharp;

namespace Paperbunkr.App.Views;

internal sealed record MatrixRainConfig(Size Bounds, string[] Glyphs, string ColorHex);

internal sealed record MatrixRainExcludeRects(IReadOnlyList<Rect> Rects);

internal sealed record MatrixRainRunState(bool ShouldRun);

internal sealed record MatrixRainDispose;

internal sealed class MatrixRainVisualHandler : CompositionCustomVisualHandler
{
    private const float CellSize = 18f;
    private const int TrailLength = 18;
    private const float MaxAlpha = 140f;

    private struct Column
    {
        public float X;
        public float HeadY;
        public float Speed;
        public int Seed;
    }

    private Size _bounds;
    private string[] _glyphs = DefaultGlyphs;
    private SKColor _color = new(0x33, 0xFF, 0x66);
    private IReadOnlyList<Rect>? _excludeRects;

    internal bool _shouldRun;
    internal bool _running;
    internal SKPaint? _paint;
    internal SKTypeface? _typeface;
    internal SKFont? _font;

    private readonly Dictionary<string, SKTypeface> _glyphTypefaces = new(StringComparer.Ordinal);

    private TimeSpan? _lastFrameTime;
    private Column[] _columns = Array.Empty<Column>();
    private readonly Random _random = new();

    private static readonly string[] DefaultGlyphs =
    {
        "ア", "イ", "ウ", "エ", "オ", "カ", "キ", "ク", "ケ", "コ", "サ", "シ", "ス", "セ", "ソ", "0", "1",
    };

    public override void OnMessage(object message)
    {
        switch (message)
        {
            case MatrixRainConfig config:
                bool sizeChanged = config.Bounds != _bounds;
                _bounds = config.Bounds;
                _glyphs = config.Glyphs.Length > 0 ? config.Glyphs : DefaultGlyphs;
                _color = SKColor.TryParse(config.ColorHex, out var parsed) ? parsed : new SKColor(0x33, 0xFF, 0x66);
                if (sizeChanged || _columns.Length == 0)
                {
                    RebuildColumns();
                }
                Invalidate();
                break;

            case MatrixRainExcludeRects exclude:
                _excludeRects = exclude.Rects;
                Invalidate();
                break;

            case MatrixRainRunState run:
                _shouldRun = run.ShouldRun;
                if (_shouldRun && !_running)
                {
                    _running = true;
                    _lastFrameTime = null;
                    RegisterForNextAnimationFrameUpdate();
                }
                break;

            case MatrixRainDispose:
                _paint?.Dispose();
                _font?.Dispose();
                foreach (var fallback in _glyphTypefaces.Values)
                {
                    if (!ReferenceEquals(fallback, _typeface))
                    {
                        fallback.Dispose();
                    }
                }

                _glyphTypefaces.Clear();
                _typeface?.Dispose();
                _paint = null;
                _font = null;
                _typeface = null;
                break;
        }
    }

    internal static SKTypeface TypefaceFor(SKTypeface primary, string glyph)
    {
        if (string.IsNullOrEmpty(glyph))
        {
            return primary;
        }

        int codepoint = char.ConvertToUtf32(glyph, 0);
        if (primary.ContainsGlyph(codepoint))
        {
            return primary;
        }

        return SKFontManager.Default.MatchCharacter(codepoint) ?? primary;
    }

    private void RebuildColumns()
    {
        int columnCount = Math.Max(1, (int)(_bounds.Width / CellSize));
        _columns = new Column[columnCount];
        for (int i = 0; i < columnCount; i++)
        {
            _columns[i] = NewColumn(i, startAboveScreen: true);
        }
    }

    private Column NewColumn(int index, bool startAboveScreen)
    {
        return new Column
        {
            X = index * CellSize,
            HeadY = startAboveScreen ? (float)(-_random.NextDouble() * _bounds.Height) : 0f,
            Speed = 60f + (float)(_random.NextDouble() * 120f),
            Seed = _random.Next(),
        };
    }

    public override void OnAnimationFrameUpdate()
    {
        if (!_shouldRun)
        {
            _running = false;
            return;
        }

        double elapsedSeconds = _lastFrameTime is { } last ? (CompositionNow - last).TotalSeconds : 0;
        _lastFrameTime = CompositionNow;
        elapsedSeconds = Math.Min(elapsedSeconds, 0.1);

        float maxY = (float)_bounds.Height + (TrailLength * CellSize);
        for (int i = 0; i < _columns.Length; i++)
        {
            var column = _columns[i];
            column.HeadY += column.Speed * (float)elapsedSeconds;
            if (column.HeadY > maxY)
            {
                _columns[i] = NewColumn(i, startAboveScreen: false);
                _columns[i].HeadY = -(float)(_random.NextDouble() * 200);
            }
            else
            {
                _columns[i] = column;
            }
        }

        Invalidate();
        RegisterForNextAnimationFrameUpdate();
    }

    public override Rect GetRenderBounds() => new(_bounds);

    public override void OnRender(ImmediateDrawingContext context)
    {
        if (_bounds.Width <= 0 || _bounds.Height <= 0)
        {
            return;
        }

        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } leaseFeature)
        {
            return;
        }

        using var lease = leaseFeature.Lease();
        var canvas = lease.SkCanvas;

        _paint ??= new SKPaint { IsAntialias = true, Color = _color };
        _typeface ??= SKTypeface.FromFamilyName("Cascadia Code") ?? SKTypeface.FromFamilyName("Consolas") ?? SKTypeface.Default;
        _font ??= new SKFont(_typeface, CellSize);
        _font.Size = CellSize;

        int saveCount = canvas.Save();
        try
        {
            if (_excludeRects is { Count: > 0 } excludeRects)
            {
                foreach (var rect in excludeRects)
                {
                    canvas.ClipRect(new SKRect((float)rect.X, (float)rect.Y, (float)rect.Right, (float)rect.Bottom), SKClipOperation.Difference);
                }
            }

            foreach (var column in _columns)
            {
                for (int row = 0; row < TrailLength; row++)
                {
                    float y = column.HeadY - (row * CellSize);
                    if (y < -CellSize || y > _bounds.Height)
                    {
                        continue;
                    }

                    int glyphIndex = (((column.Seed + (row * 7)) % _glyphs.Length) + _glyphs.Length) % _glyphs.Length;
                    float fade = row == 0 ? 1f : 0.7f * (1f - (row / (float)TrailLength));
                    byte alpha = (byte)(fade * MaxAlpha);
                    _paint.Color = _color.WithAlpha(alpha);
                    string glyph = _glyphs[glyphIndex];
                    if (!_glyphTypefaces.TryGetValue(glyph, out var glyphTypeface))
                    {
                        glyphTypeface = TypefaceFor(_typeface, glyph);
                        _glyphTypefaces[glyph] = glyphTypeface;
                    }

                    _font.Typeface = glyphTypeface;
                    canvas.DrawText(glyph, column.X, y, _font, _paint);
                }
            }
        }
        finally
        {
            canvas.RestoreToCount(saveCount);
        }
    }
}
