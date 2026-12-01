using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Services.Reader.Panels;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public partial class PageCanvas
{
    public static readonly StyledProperty<bool> GuidedViewProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(GuidedView));

    public static readonly StyledProperty<PagePanels?> PanelsProperty =
        AvaloniaProperty.Register<PageCanvas, PagePanels?>(nameof(Panels));

    public static readonly StyledProperty<bool> SmartDoubleClickZoomProperty =
        AvaloniaProperty.Register<PageCanvas, bool>(nameof(SmartDoubleClickZoom));

    public static readonly StyledProperty<ICommand?> EnsurePanelsCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(EnsurePanelsCommand));

    public static readonly StyledProperty<ICommand?> ToggleGuidedViewCommandProperty =
        AvaloniaProperty.Register<PageCanvas, ICommand?>(nameof(ToggleGuidedViewCommand));

    public bool GuidedView
    {
        get => GetValue(GuidedViewProperty);
        set => SetValue(GuidedViewProperty, value);
    }

    public PagePanels? Panels
    {
        get => GetValue(PanelsProperty);
        set => SetValue(PanelsProperty, value);
    }

    public bool SmartDoubleClickZoom
    {
        get => GetValue(SmartDoubleClickZoomProperty);
        set => SetValue(SmartDoubleClickZoomProperty, value);
    }

    public ICommand? EnsurePanelsCommand
    {
        get => GetValue(EnsurePanelsCommandProperty);
        set => SetValue(EnsurePanelsCommandProperty, value);
    }

    public ICommand? ToggleGuidedViewCommand
    {
        get => GetValue(ToggleGuidedViewCommandProperty);
        set => SetValue(ToggleGuidedViewCommandProperty, value);
    }

    private int _panelIndex = -1;
    private bool _landingPending;
    private bool _landingForward = true;
    private bool _lastTurnReadingForward = true;
    private bool _viewDirty;
    private bool _applyingView;
    private (double Zoom, double PanX, double PanY)? _smartRestore;
    private ZoomPanTween? _tween;
    private long _tweenStartTimestamp;
    private bool _tweenFrameRequested;
    private PendingSmartDoubleClick? _pendingSmartDoubleClick;

    private sealed record PendingSmartDoubleClick(object Page, Point Position, double Zoom, double PanX, double PanY, bool Guided);

    private bool GuidedActive => GuidedView && !IsContinuous && SecondaryPage is null && Page is not null;

    private IReadOnlyList<PanelRect> DetectedShownPanels()
    {
        if (Panels is not { } panels)
        {
            return [];
        }

        int rotation = EffectiveRotationDegrees();
        return rotation == 0 ? panels.Rects : panels.Rects.Select(r => PanelViewMath.RotateRect(r, rotation)).ToList();
    }

    private IReadOnlyList<PanelRect> ShownPanels() =>
        PanelViewMath.SplitOversized(DetectedShownPanels(), EffectivePixelSize(), Bounds.Size, FitMode, FitOnlyIfOversized, ReadingMode == ReadingMode.RightToLeft);

    private Point? PagePointAtCanvas(Point canvasPoint) =>
        PanelViewMath.PagePointAt(canvasPoint, Bounds.Size, EffectivePixelSize(), ZoomLevel, PanOffsetX, PanOffsetY, FitMode, FitOnlyIfOversized);

    private void OnPanelPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == PageProperty)
        {
            _tween = null;
            _panelIndex = -1;
            _viewDirty = false;
            _smartRestore = null;
            _pendingSmartDoubleClick = null;
            _landingPending = GuidedView && !IsContinuous && SecondaryPage is null;
            _landingForward = _lastTurnReadingForward;
            _lastTurnReadingForward = true;
            if (_landingPending && Page is not null)
            {
                ApplyView(ZoomPanMath.FitZoom, 0, 0);
            }

            TryApplyPendingLanding();
        }
        else if (change.Property == PanelsProperty)
        {
            if (_pendingSmartDoubleClick is null)
            {
                TryApplyPendingLanding();
            }
            else
            {
                _landingPending = false;
            }

            UpdatePartLabel();
            CompletePendingSmartDoubleClick();
        }
        else if (change.Property == GuidedViewProperty)
        {
            _pendingSmartDoubleClick = null;
            _panelIndex = -1;
            _viewDirty = false;
            if (GuidedView)
            {
                _landingPending = true;
                _landingForward = true;
                TryApplyPendingLanding();
            }
            else
            {
                _landingPending = false;
                TweenTo(ZoomPanMath.FitZoom, 0, 0);
            }

            UpdatePartLabel();
        }
        else if (!_applyingView && (change.Property == ZoomLevelProperty || change.Property == PanOffsetXProperty || change.Property == PanOffsetYProperty))
        {
            _tween = null;
            _pendingSmartDoubleClick = null;
            _viewDirty = true;
            if (!_zoomApplying)
            {
                _zoomGoal = null;
            }
        }
    }

    private void ApplyView(double zoom, double panX, double panY)
    {
        _applyingView = true;
        try
        {
            ZoomLevel = zoom;
            PanOffsetX = panX;
            PanOffsetY = panY;
        }
        finally
        {
            _applyingView = false;
        }
    }

    private void TweenTo(double zoom, double panX, double panY)
    {
        _zoomGoal = null;
        if (!Paperbunkr.App.Theming.Motion.MotionPolicy.AllowsMotion(Paperbunkr.App.Theming.Motion.MotionRole.Travel) || Bounds.Width <= 0 || Bounds.Height <= 0 || TopLevel.GetTopLevel(this) is null)
        {
            _tween = null;
            ApplyView(zoom, panX, panY);
            return;
        }

        _tween = new ZoomPanTween(ZoomLevel, PanOffsetX, PanOffsetY, zoom, panX, panY, ZoomPanTween.DefaultDurationMs);
        _tweenStartTimestamp = Stopwatch.GetTimestamp();
        RequestTweenFrame();
    }

    private void RequestTweenFrame()
    {
        if (_tweenFrameRequested || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _tweenFrameRequested = true;
        top.RequestAnimationFrame(_ => OnTweenFrame());
    }

    private void OnTweenFrame()
    {
        _tweenFrameRequested = false;
        if (_tween is not { } tween)
        {
            return;
        }

        double elapsed = Stopwatch.GetElapsedTime(_tweenStartTimestamp).TotalMilliseconds;
        var (zoom, panX, panY) = tween.Evaluate(elapsed);
        ApplyView(zoom, panX, panY);
        if (tween.IsComplete(elapsed))
        {
            _tween = null;
        }
        else
        {
            RequestTweenFrame();
        }
    }

    internal void CompleteTweenForTest()
    {
        if (_tween is { } tween)
        {
            var (zoom, panX, panY) = tween.Evaluate(tween.DurationMs);
            _tween = null;
            ApplyView(zoom, panX, panY);
        }
    }

    internal bool IsTweening => _tween is not null;

    private void ShowPanel(int index, IReadOnlyList<PanelRect> panels)
    {
        if (index < 0 || index >= panels.Count)
        {
            return;
        }

        var (zoom, panX, panY) = Panels is { Confident: true }
            ? PanelViewMath.ForPanel(panels[index], EffectivePixelSize(), Bounds.Size, FitMode, FitOnlyIfOversized)
            : (ZoomPanMath.FitZoom, 0.0, 0.0);
        _panelIndex = index;
        _viewDirty = false;
        TweenTo(zoom, panX, panY);
        UpdatePartLabel();
    }

    private void TryApplyPendingLanding()
    {
        if (!_landingPending || !GuidedActive || Panels is null)
        {
            return;
        }

        var panels = ShownPanels();
        if (panels.Count == 0)
        {
            _landingPending = false;
            return;
        }

        _landingPending = false;
        ShowPanel(PanelStepper.Landing(panels.Count, _landingForward), panels);
    }

    private int CurrentPanelIndex(IReadOnlyList<PanelRect> panels)
    {
        if (_panelIndex >= 0 && _panelIndex < panels.Count && !_viewDirty)
        {
            return _panelIndex;
        }

        if (ZoomPanMath.IsFit(ZoomLevel) && Math.Abs(PanOffsetX) < 0.5 && Math.Abs(PanOffsetY) < 0.5)
        {
            return -1;
        }

        return PanelViewMath.CurrentPanelIndex(panels, Bounds.Size, EffectivePixelSize(), ZoomLevel, PanOffsetX, PanOffsetY, FitMode, FitOnlyIfOversized);
    }

    private bool TryStepPanel(bool spatialForward)
    {
        var panels = ShownPanels();
        if (panels.Count == 0)
        {
            return false;
        }

        bool forward = SpatialTurnsFlipped ? !spatialForward : spatialForward;
        var (outcome, index) = PanelStepper.Step(panels.Count, CurrentPanelIndex(panels), forward);
        if (outcome != PanelStepOutcome.Moved)
        {
            return false;
        }

        ShowPanel(index, panels);
        return true;
    }

    private void NoteTurnDirection(bool spatialForward) => _lastTurnReadingForward = SpatialTurnsFlipped ? !spatialForward : spatialForward;

    private string? GuidedPartLabel(out int count, out int current)
    {
        count = 1;
        current = 0;
        if (!GuidedActive)
        {
            return null;
        }

        if (Panels is { Confident: false })
        {
            return "No panels found";
        }

        if (Panels is not { Confident: true })
        {
            return null;
        }

        var shown = ShownPanels();
        if (_panelIndex < 0 || _panelIndex >= shown.Count)
        {
            return null;
        }

        count = shown.Count;
        current = _panelIndex;
        return PanelStepper.Label(_panelIndex, shown.Count);
    }

    private Point _tapPoint;
    private TapRecord? _lastTapTurn;

    private readonly record struct TapRecord(long Timestamp, Point Point, bool PageTurned, bool SpatialForward, int PanelBefore, double ZoomBefore, double PanXBefore, double PanYBefore);

    private void TapTurn(bool spatialForward, Func<bool> turn)
    {
        var pageBefore = Page;
        int panelBefore = _panelIndex;
        double zoomBefore = ZoomLevel, panXBefore = PanOffsetX, panYBefore = PanOffsetY;
        bool executed = turn();
        bool pageTurned = executed && !ReferenceEquals(Page, pageBefore);
        bool panelStepped = executed && _panelIndex != panelBefore;
        _lastTapTurn = pageTurned || panelStepped
            ? new TapRecord(Stopwatch.GetTimestamp(), _tapPoint, pageTurned, spatialForward, panelBefore, zoomBefore, panXBefore, panYBefore)
            : null;
    }

    private void UndoTapTurnForDoubleClick(Point point)
    {
        if (_lastTapTurn is not { } last)
        {
            return;
        }

        _lastTapTurn = null;
        bool recent = Stopwatch.GetElapsedTime(last.Timestamp).TotalMilliseconds <= 700;
        bool near = Math.Abs(point.X - last.Point.X) <= 12 && Math.Abs(point.Y - last.Point.Y) <= 12;
        if (!recent || !near)
        {
            return;
        }

        if (last.PageTurned)
        {
            ExecuteTurn(!last.SpatialForward);
            return;
        }

        _tween = null;
        _panelIndex = last.PanelBefore;
        ApplyView(last.ZoomBefore, last.PanXBefore, last.PanYBefore);
        UpdatePartLabel();
    }

    private bool TrySmartDoubleClick(Point canvasPoint)
    {
        if (!SmartDoubleClickZoom || IsContinuous || SecondaryPage is not null || Page is null)
        {
            return false;
        }

        if (_smartRestore is { } restore && !GuidedView)
        {
            _smartRestore = null;
            _panelIndex = -1;
            TweenTo(restore.Zoom, restore.PanX, restore.PanY);
            UpdatePartLabel();
            return true;
        }

        if (Panels is null)
        {
            if (EnsurePanelsCommand is null)
            {
                return false;
            }

            _pendingSmartDoubleClick = new(Page, canvasPoint, ZoomLevel, PanOffsetX, PanOffsetY, GuidedView);
            _landingPending = false;
            EnsurePanelsCommand.Execute(null);
            return true;
        }

        return ApplySmartDoubleClickWithPanels(canvasPoint);
    }

    private bool ApplySmartDoubleClickWithPanels(Point canvasPoint)
    {
        if (Panels is not { Confident: true })
        {
            return false;
        }

        var panels = ShownPanels();
        if (GuidedView)
        {
            if (!ZoomPanMath.IsFit(ZoomLevel))
            {
                _panelIndex = -1;
                TweenTo(ZoomPanMath.FitZoom, 0, 0);
                UpdatePartLabel();
                return true;
            }

            int at = PagePointAtCanvas(canvasPoint) is { } pagePoint ? PanelStepper.ContainingIndex(panels, pagePoint.X, pagePoint.Y) : -1;
            ShowPanel(at >= 0 ? at : Math.Max(0, _panelIndex), panels);
            return true;
        }

        if (!ZoomPanMath.IsFit(ZoomLevel))
        {
            return false;
        }

        if (PagePointAtCanvas(canvasPoint) is not { } point)
        {
            return false;
        }

        int index = PanelStepper.ContainingIndex(panels, point.X, point.Y);
        if (index < 0)
        {
            return false;
        }

        var (zoom, panX, panY) = PanelViewMath.ForPanel(panels[index], EffectivePixelSize(), Bounds.Size, FitMode, FitOnlyIfOversized);
        _smartRestore = (ZoomLevel, PanOffsetX, PanOffsetY);
        TweenTo(zoom, panX, panY);
        return true;
    }

    private void CompletePendingSmartDoubleClick()
    {
        if (_pendingSmartDoubleClick is not { } pending || Panels is null)
        {
            return;
        }

        _pendingSmartDoubleClick = null;
        if (!ReferenceEquals(Page, pending.Page) || GuidedView != pending.Guided || ZoomLevel != pending.Zoom || PanOffsetX != pending.PanX || PanOffsetY != pending.PanY)
        {
            return;
        }

        if (!ApplySmartDoubleClickWithPanels(pending.Position))
        {
            ToggleZoom(pending.Position);
        }
    }

    public Rect GetPageScreenRect()
    {
        var content = EffectivePixelSize();
        double baseScale = ZoomPanMath.ComputeBaseScale(Bounds.Size, content, FitMode, FitOnlyIfOversized);
        double displayedW = content.Width * baseScale * ZoomLevel;
        double displayedH = content.Height * baseScale * ZoomLevel;
        return new Rect(((Bounds.Width - displayedW) / 2) + PanOffsetX, ((Bounds.Height - displayedH) / 2) + PanOffsetY, displayedW, displayedH);
    }

    public IReadOnlyList<PanelRect> GetShownPanels() => DetectedShownPanels();
}
