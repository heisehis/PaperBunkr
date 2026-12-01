using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;

namespace Paperbunkr.App.Services.Reader.Panels;

public static class PanelDetectionService
{
    public const double TallAspect = 2.4;

    private static readonly object Gate = new();
    private static OnnxPanelDetector? _onnx;
    private static bool _onnxTried;
    private static bool _onnxFailed;

    private static readonly System.Threading.ReaderWriterLockSlim SessionLock = new();
    private static string? _modelPath;
    private static string? _modelSha256;

    public const string ModelName = "manga-panel-detector-yolo26n-onnx1024";

    public static string? ModelSha256
    {
        get { lock (Gate) { return _onnx is null ? null : _modelSha256; } }
    }

    public static string ModelPath
    {
        get => _modelPath ?? Path.Combine(AppContext.BaseDirectory, "Models", "panel-detector.onnx");
        set
        {
            lock (Gate)
            {
                _modelPath = value;
                _modelSha256 = null;
                _onnx?.Dispose();
                _onnx = null;
                _onnxTried = false;
                _onnxFailed = false;
            }
        }
    }

    public static bool OnnxAvailable => GetOnnx() is not null;

    public static bool UseCpuArena { get; set; }

    public static bool UseOnnx { get; set; } = true;

    private static OnnxPanelDetector? GetOnnx()
    {
        if (!UseOnnx)
        {
            return null;
        }

        lock (Gate)
        {
            if (_onnxTried)
            {
                return _onnx;
            }

            _onnxTried = true;
            try
            {
                if (File.Exists(ModelPath))
                {
                    _onnx = new OnnxPanelDetector(ModelPath, UseCpuArena);

                    _modelSha256 ??= HashFile(ModelPath);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _onnx = null;
            }

            return _onnx;
        }
    }

    private static string? HashFile(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static PagePanels Detect(SKBitmap page, bool rightToLeft)
    {
        try
        {
            if (page.Width < 16 || page.Height < 16)
            {
                return PagePanels.Whole;
            }

            return page.Height > TallAspect * page.Width ? DetectTall(page, rightToLeft) : DetectPage(page, rightToLeft);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ObjectDisposedException or IOException)
        {
            return PagePanels.Whole;
        }
    }

    private static PagePanels DetectPage(SKBitmap page, bool rightToLeft)
    {
        bool failed = false;
        SessionLock.EnterReadLock();
        try
        {
            var onnx = GetOnnx();
            if (onnx is not null)
            {
                try
                {
                    var result = onnx.Detect(page, rightToLeft);
                    if (result.Confident)
                    {
                        return result;
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    failed = true;
                }
            }
        }
        finally
        {
            SessionLock.ExitReadLock();
        }

        if (failed)
        {
            Unload(failedForGood: true);
        }

        return SkPanelAnalyzer.Analyze(page, rightToLeft);
    }

    public static void Unload() => Unload(failedForGood: false);

    private static void Unload(bool failedForGood)
    {
        SessionLock.EnterWriteLock();
        try
        {
            lock (Gate)
            {
                _onnx?.Dispose();
                _onnx = null;
                _onnxFailed |= failedForGood;
                _onnxTried = _onnxFailed;
            }
        }
        finally
        {
            SessionLock.ExitWriteLock();
        }
    }

    public static bool IsLoaded
    {
        get { lock (Gate) { return _onnx is not null; } }
    }

    private static PagePanels DetectTall(SKBitmap strip, bool rightToLeft) => SkPanelAnalyzer.AnalyzeStrip(strip);
}
