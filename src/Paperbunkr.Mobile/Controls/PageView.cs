using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Paperbunkr.Mobile.Controls;

/// <summary>
/// Draws one page fitted to the control and owns the reading gestures (they are the control's own mechanics, which the input rule
/// allows; nothing here is a hotkey):
/// <list type="bullet">
/// <item>tap on the left/right third → <see cref="TurnRequested"/>; centre third → <see cref="ChromeToggleRequested"/>. A single tap
/// waits <see cref="SingleTapDelay"/> so it doesn't also fire on the first tap of a double tap;</item>
/// <item>double tap → fit ↔ 2x around the tap;</item>
/// <item>pinch → zoom around the fingers (1x-5x);</item>
/// <item>one-finger drag → pan while zoomed; a mostly horizontal swipe turns the page (while zoomed, only past an edge that was
/// already showing).</item>
/// </list>
/// The geometry lives in <see cref="PageGestureModel"/>. A new <see cref="Source"/> keeps the zoom only if it's a sharper copy of the
/// same page (<see cref="PageKey"/> unchanged).
/// </summary>
public sealed class PageView : Control
{
    public static readonly TimeSpan SingleTapDelay = TimeSpan.FromMilliseconds(250);

    public static readonly StyledProperty<Bitmap?> SourceProperty =
        AvaloniaProperty.Register<PageView, Bitmap?>(nameof(Source));

    /// <summary>Identifies the page shown; when it changes the view goes back to fit.</summary>
    public static readonly StyledProperty<int> PageKeyProperty =
        AvaloniaProperty.Register<PageView, int>(nameof(PageKey));

    private readonly PageGestureModel model = new();
    private readonly DispatcherTimer tapTimer;
    private readonly Dictionary<IPointer, Point> pointers = new();
    private Point? pendingTap;
    private Point dragStart;
    private Point lastDrag;
    private bool dragging;
    private bool leftEdgeAtStart;
    private bool rightEdgeAtStart;
    private bool pinching;
    private double pinchStartZoom;

    static PageView()
    {
        AffectsRender<PageView>(SourceProperty);
        FocusableProperty.OverrideDefaultValue<PageView>(false);
    }

    public PageView()
    {
        ClipToBounds = true;
        tapTimer = new DispatcherTimer { Interval = SingleTapDelay };
        tapTimer.Tick += (_, _) => FirePendingTap();
        GestureRecognizers.Add(new PinchGestureRecognizer());
        AddHandler(InputElement.PinchEvent, OnPinch);
        AddHandler(InputElement.PinchEndedEvent, OnPinchEnded);
        Tapped += OnTapped;
        DoubleTapped += OnDoubleTapped;
    }

    public event Action<PhysicalSide>? TurnRequested;

    public event Action? ChromeToggleRequested;

    /// <summary>Raised when a zoom gesture ends, with the new zoom (1 = fit), so a sharper decode can be requested.</summary>
    public event Action<double>? ZoomSettled;

    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public int PageKey
    {
        get => GetValue(PageKeyProperty);
        set => SetValue(PageKeyProperty, value);
    }

    /// <summary>For tests and the view: the current geometry.</summary>
    internal PageGestureModel Model => model;

    public bool IsZoomed => model.IsZoomed;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PageKeyProperty)
            model.Reset(Bounds.Size, PageAspect());
        else if (change.Property == SourceProperty && Source is not null && model.PageSize == default)
            model.Reset(Bounds.Size, PageAspect());
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (model.PageSize == default)
            model.Reset(e.NewSize, PageAspect());
        else
            model.Resize(e.NewSize);
        InvalidateVisual();
    }

    private Size PageAspect() => Source is { } b ? b.Size : default;

    public override void Render(DrawingContext context)
    {
        // Paint the whole control, transparent: Avalonia hit-tests only what a control draws, so without this a tap beside a narrow
        // page (a webtoon strip, a single page in landscape) hit nothing and the reader couldn't turn or open its chrome (found in
        // the Step 9 sweep on the phone).
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Source is not { } bitmap)
            return;
        if (model.PageSize == default || model.Viewport != Bounds.Size)
        {
            if (model.PageSize == default)
                model.Reset(Bounds.Size, bitmap.Size);
            else
                model.Resize(Bounds.Size);
        }
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
            context.DrawImage(bitmap, new Rect(bitmap.Size), model.DisplayRect);
    }

    // ---- taps

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        pendingTap = e.GetPosition(this);
        tapTimer.Stop();
        tapTimer.Start();
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        tapTimer.Stop();
        pendingTap = null;
        model.ToggleZoom(e.GetPosition(this));
        InvalidateVisual();
        ZoomSettled?.Invoke(model.Zoom);
        e.Handled = true;
    }

    private void FirePendingTap()
    {
        tapTimer.Stop();
        if (pendingTap is not { } at)
            return;
        pendingTap = null;
        HandleSingleTap(at);
    }

    /// <summary>The single-tap decision (also called directly by tests).</summary>
    internal void HandleSingleTap(Point at)
    {
        switch (model.ClassifyTap(at))
        {
            case TapZone.Centre:
                ChromeToggleRequested?.Invoke();
                break;
            case TapZone.Left when !model.IsZoomed:
                TurnRequested?.Invoke(PhysicalSide.Left);
                break;
            case TapZone.Right when !model.IsZoomed:
                TurnRequested?.Invoke(PhysicalSide.Right);
                break;
        }
    }

    // ---- one-finger drag: pan and swipe

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        pointers[e.Pointer] = e.GetPosition(this);
        if (pointers.Count == 1 && !pinching)
        {
            dragStart = lastDrag = e.GetPosition(this);
            dragging = true;
            leftEdgeAtStart = model.AtEdge(PhysicalSide.Left);
            rightEdgeAtStart = model.AtEdge(PhysicalSide.Right);
        }
        else
        {
            dragging = false; // a second finger: this is a pinch, not a drag
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!pointers.ContainsKey(e.Pointer))
            return;
        var position = e.GetPosition(this);
        pointers[e.Pointer] = position;
        if (!dragging || pinching || pointers.Count != 1)
            return;
        if (model.IsZoomed)
        {
            model.Pan(position - lastDrag);
            InvalidateVisual();
        }
        lastDrag = position;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        bool wasDrag = dragging && pointers.Count == 1 && !pinching;
        pointers.Remove(e.Pointer);
        if (wasDrag)
            FinishDrag(e.GetPosition(this) - dragStart);
        dragging = false;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        pointers.Remove(e.Pointer);
        dragging = false;
    }

    /// <summary>The end-of-drag decision (also called directly by tests).</summary>
    internal void FinishDrag(Vector total)
    {
        var side = PageGestureModel.SwipeTurn(total, model.IsZoomed, leftEdgeAtStart, rightEdgeAtStart);
        if (side is { } s)
        {
            tapTimer.Stop();
            pendingTap = null;
            TurnRequested?.Invoke(s);
        }
    }

    // ---- pinch

    private void OnPinch(object? sender, PinchEventArgs e)
    {
        if (!pinching)
        {
            pinching = true;
            pinchStartZoom = model.Zoom;
            dragging = false;
        }
        model.ZoomAround(pinchStartZoom * e.Scale, e.ScaleOrigin);
        InvalidateVisual();
        e.Handled = true;
    }

    private void OnPinchEnded(object? sender, PinchEndedEventArgs e)
    {
        pinching = false;
        ZoomSettled?.Invoke(model.Zoom);
    }
}
