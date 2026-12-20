using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Paperbunkr.App.Views.Splash;

namespace Paperbunkr.App.Views;

public sealed class SplashEffectLayer : Control
{
    public const string DotsEffect = "dots";

    private const double SettledSeconds = 3;

    private double _startSeconds;
    private double _nowSeconds;
    private bool _running;
    private string _effect = DotsEffect;
    private SplashScene? _scene;
    private double _progress;
    private string _status = string.Empty;
    private string _version = string.Empty;

    public SplashEffectLayer()
    {
        IsHitTestVisible = false;
    }

    public string EffectName
    {
        get => _effect;
        set
        {
            _effect = string.IsNullOrEmpty(value) ? DotsEffect : value;
            _scene = SplashScenes.Create(_effect);
            InvalidateVisual();
        }
    }

    public Color Surface { get; set; } = Colors.Black;

    public Color Accent { get; set; } = Colors.Orange;

    public Color Ink { get; set; } = Colors.White;

    public double Progress
    {
        get => _progress;
        set
        {
            _progress = Math.Clamp(value, 0, 1);
            InvalidateVisual();
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            _status = value ?? string.Empty;
            InvalidateVisual();
        }
    }

    public string Version
    {
        get => _version;
        set
        {
            _version = value ?? string.Empty;
            InvalidateVisual();
        }
    }

    public bool IsRunning => _running;

    public bool IsActiveEffect => _scene is not null;

    public void Start()
    {
        if (_running || _scene is null || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        _running = true;
        _startSeconds = double.NaN;
        topLevel.RequestAnimationFrame(OnFrame);
    }

    public void Stop() => _running = false;

    public void Restart()
    {
        if (_running)
        {
            _startSeconds = double.NaN;
        }
        else
        {
            Start();
        }
    }

    public void ShowStatic() => ShowAt(SettledSeconds);

    internal void ShowAt(double seconds)
    {
        _nowSeconds = seconds;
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

    public override void Render(DrawingContext context)
    {
        if (_scene is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        context.FillRectangle(new SolidColorBrush(Surface), new Rect(Bounds.Size));
        using (context.PushClip(new Rect(Bounds.Size)))
        {
            _scene.Draw(new SceneFrame
            {
                Dc = context,
                W = Bounds.Width,
                H = Bounds.Height,
                T = _nowSeconds,
                Surface = Surface,
                Ink = Ink,
                Accent = Accent,
                Progress = _progress,
                Status = _status,
                Version = _version,
            });
        }
    }
}
