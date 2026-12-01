using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace Paperbunkr.App.Services.Reader.Panels;

public sealed class OnnxPanelDetector : IDisposable
{
    public const int InputSize = 1024;

    private readonly int _size;

    public const float MinScore = 0.25f;

    public const double MinSide = 0.03;

    public const int MaxIntraOpThreads = 2;

    private const byte PadValue = 114;
    private const int PanelClass = 0;

    private readonly InferenceSession _session;
    private readonly string _inputName;

    private float[]? _spareInput;

    public OnnxPanelDetector(string modelPath, bool cpuArena = true)
    {
        using var options = new SessionOptions
        {
            IntraOpNumThreads = Math.Min(MaxIntraOpThreads, Environment.ProcessorCount),
            EnableCpuMemArena = cpuArena,
        };
        _session = new InferenceSession(modelPath, options);
        _inputName = _session.InputMetadata.Keys.First();

        var dims = _session.InputMetadata[_inputName].Dimensions;
        _size = dims.Length == 4 && dims[2] > 0 && dims[2] == dims[3] ? dims[2] : InputSize;
    }

    public int ModelInputSize => _size;

    public PagePanels Detect(SKBitmap page, bool rightToLeft)
    {
        var boxes = Run(page);
        if (boxes.Count > 0)
        {
            boxes.AddRange(FindBorderlessBands(page, boxes));
        }

        return ToPanels(boxes, rightToLeft);
    }

    public List<PanelRect> Run(SKBitmap page)
    {
        int w = page.Width;
        int h = page.Height;
        if (w < 16 || h < 16)
        {
            return [];
        }

        double scale = _size / (double)Math.Max(w, h);
        int nw = Math.Max(1, (int)Math.Round(w * scale));
        int nh = Math.Max(1, (int)Math.Round(h * scale));
        int padX = (_size - nw) / 2;
        int padY = (_size - nh) / 2;

        using var resized = page.Resize(new SKImageInfo(nw, nh, SKColorType.Rgba8888, SKAlphaType.Unpremul), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        if (resized is null)
        {
            return [];
        }

        int plane = _size * _size;
        float[] buffer = System.Threading.Interlocked.Exchange(ref _spareInput, null) ?? new float[3 * plane];
        try
        {
            return Run(page, buffer, resized, scale, nw, nh, padX, padY);
        }
        finally
        {
            _spareInput = buffer;
        }
    }

    private List<PanelRect> Run(SKBitmap page, float[] buffer, SKBitmap resized, double scale, int nw, int nh, int padX, int padY)
    {
        int w = page.Width;
        int h = page.Height;
        int plane = _size * _size;
        var input = new DenseTensor<float>(buffer, [1, 3, _size, _size]);
        var span = buffer.AsSpan();
        span.Fill(PadValue / 255f);
        var pixels = resized.Pixels;
        for (int y = 0; y < nh; y++)
        {
            int row = ((y + padY) * _size) + padX;
            for (int x = 0; x < nw; x++)
            {
                var c = pixels[(y * nw) + x];
                float a = c.Alpha / 255f;
                span[row + x] = ((c.Red / 255f) * a) + (1 - a);
                span[plane + row + x] = ((c.Green / 255f) * a) + (1 - a);
                span[(2 * plane) + row + x] = ((c.Blue / 255f) * a) + (1 - a);
            }
        }

        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, input)]);
        var output = results.First().AsTensor<float>();
        int count = output.Dimensions[1];
        int stride = output.Dimensions[2];
        var data = output.ToArray();

        var boxes = new List<PanelRect>();
        for (int i = 0; i < count; i++)
        {
            int o = i * stride;
            float score = data[o + 4];
            int cls = (int)Math.Round(data[o + 5]);
            if (cls != PanelClass || score < MinScore)
            {
                continue;
            }

            double x1 = Math.Clamp((data[o] - padX) / scale / w, 0, 1);
            double y1 = Math.Clamp((data[o + 1] - padY) / scale / h, 0, 1);
            double x2 = Math.Clamp((data[o + 2] - padX) / scale / w, 0, 1);
            double y2 = Math.Clamp((data[o + 3] - padY) / scale / h, 0, 1);
            if (x2 - x1 < MinSide || y2 - y1 < MinSide)
            {
                continue;
            }

            boxes.Add(new PanelRect(x1, y1, x2 - x1, y2 - y1));
        }

        return boxes;
    }

    public const double MinBandHeight = 0.08;

    public const double MinBandContrast = 22;

    public static List<PanelRect> FindBorderlessBands(SKBitmap page, IReadOnlyList<PanelRect> boxes)
    {
        var found = new List<PanelRect>();

        var covered = boxes.OrderBy(b => b.Y).ToList();
        double cursor = 0;
        foreach (var b in covered)
        {
            if (b.Y - cursor >= MinBandHeight)
            {
                TryAddRegion(page, 0, 1, cursor, b.Y, found);
            }

            cursor = Math.Max(cursor, b.Bottom);
        }

        if (1 - cursor >= MinBandHeight)
        {
            TryAddRegion(page, 0, 1, cursor, 1, found);
        }

        foreach (var row in PanelOrdering.Rows(boxes))
        {
            double top = row.Min(r => r.Y);
            double bottom = row.Max(r => r.Bottom);
            double x = 0;
            foreach (var r in row.OrderBy(r => r.X))
            {
                if (r.X - x >= MinBandWidth)
                {
                    TryAddRegion(page, x, r.X, top, bottom, found);
                }

                x = Math.Max(x, r.Right);
            }

            if (1 - x >= MinBandWidth)
            {
                TryAddRegion(page, x, 1, top, bottom, found);
            }
        }

        return found;
    }

    public const double MinBandWidth = 0.20;

    private static void TryAddRegion(SKBitmap page, double left, double right, double top, double bottom, List<PanelRect> found)
    {
        int x0 = (int)Math.Round(left * page.Width);
        int x1 = Math.Min(page.Width, (int)Math.Round(right * page.Width));
        int y0 = (int)Math.Round(top * page.Height);
        int y1 = Math.Min(page.Height, (int)Math.Round(bottom * page.Height));
        if (y1 - y0 < 8 || x1 - x0 < 8)
        {
            return;
        }

        int stepX = Math.Max(1, (x1 - x0) / 48);
        int stepY = Math.Max(1, (y1 - y0) / 48);
        double sum = 0, sumSq = 0;
        int n = 0;
        for (int y = y0; y < y1; y += stepY)
        {
            for (int x = x0; x < x1; x += stepX)
            {
                var c = page.GetPixel(x, y);
                double l = (0.299 * c.Red) + (0.587 * c.Green) + (0.114 * c.Blue);
                sum += l;
                sumSq += l * l;
                n++;
            }
        }

        if (n == 0)
        {
            return;
        }

        double mean = sum / n;
        double sd = Math.Sqrt(Math.Max(0, (sumSq / n) - (mean * mean)));
        if (sd >= MinBandContrast)
        {
            found.Add(new PanelRect(left, top, right - left, bottom - top));
        }
    }

    public static PagePanels ToPanels(IReadOnlyList<PanelRect> boxes, bool rightToLeft)
    {
        if (boxes.Count == 0)
        {
            return PagePanels.Whole;
        }

        return new PagePanels(PanelOrdering.Sort(boxes, rightToLeft), Confident: true);
    }

    public void Dispose() => _session.Dispose();
}
