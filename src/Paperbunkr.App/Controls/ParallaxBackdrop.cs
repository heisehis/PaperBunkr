using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Paperbunkr.App.Theming.Motion;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public sealed class ParallaxBackdrop : Control
{
    public static readonly StyledProperty<IImage?> SourceProperty =
        AvaloniaProperty.Register<ParallaxBackdrop, IImage?>(nameof(Source));

    private ScrollViewer? _scrollViewer;
    private double _offset;

    static ParallaxBackdrop()
    {
        AffectsRender<ParallaxBackdrop>(SourceProperty);
        ClipToBoundsProperty.OverrideDefaultValue<ParallaxBackdrop>(true);
    }

    public IImage? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public double Offset => _offset;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _scrollViewer = this.FindAncestorOfType<ScrollViewer>();
        if (_scrollViewer is not null)
        {
            _scrollViewer.ScrollChanged += OnScrollChanged;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_scrollViewer is not null)
        {
            _scrollViewer.ScrollChanged -= OnScrollChanged;
            _scrollViewer = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e) => UpdateOffset();

    public void UpdateOffset()
    {
        double scrolledPast = _scrollViewer is not null && this.TranslatePoint(new Point(0, 0), _scrollViewer) is { } topLeft
            ? -topLeft.Y
            : 0;
        ApplyScroll(scrolledPast);
    }

    internal void ApplyScroll(double scrolledPast)
    {
        double next = MotionPolicy.AllowsContinuous() ? ParallaxMath.Offset(scrolledPast, Bounds.Height) : 0;

        if (Math.Abs(next - _offset) > 0.01)
        {
            _offset = next;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        if (Source is not { } image || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        double overscan = Bounds.Height * ParallaxMath.DefaultOverscan;
        var dest = new Rect(0, -overscan + _offset, Bounds.Width, Bounds.Height + (2 * overscan));

        var size = image.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        double destAspect = dest.Width / dest.Height;
        double srcAspect = size.Width / size.Height;
        Rect src = srcAspect > destAspect
            ? new Rect((size.Width - (size.Height * destAspect)) / 2, 0, size.Height * destAspect, size.Height)
            : new Rect(0, (size.Height - (size.Width / destAspect)) / 2, size.Width, size.Width / destAspect);

        context.DrawImage(image, src, dest);
    }
}
