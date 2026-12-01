using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Views;

public partial class PageCanvas
{
    private const double ZoomSmoothingSeconds = 0.07;

    private const double ZoomSnapLog = 0.002;

    private double? _zoomGoal;
    private Point _zoomAnchor;
    private bool _zoomFrameRequested;
    private bool _zoomApplying;
    private long _zoomLastFrameTimestamp;

    internal double? ZoomGoal => _zoomGoal;

    public void SmoothZoomBy(double factor, Point? anchor = null) =>
        SmoothZoomTo((_zoomGoal ?? ZoomLevel) * factor, anchor);

    public void SmoothZoomTo(double goal, Point? anchor = null)
    {
        goal = ZoomPanMath.ClampZoom(goal, ZoomPanMath.MaxZoom, MinZoomLevel);
        _zoomAnchor = anchor ?? new Point(Bounds.Width / 2, Bounds.Height / 2);
        _tween = null;
        if (!Paperbunkr.App.Theming.Motion.MotionPolicy.AllowsMotion(Paperbunkr.App.Theming.Motion.MotionRole.Travel) || Bounds.Width <= 0 || Bounds.Height <= 0 || TopLevel.GetTopLevel(this) is null)
        {
            _zoomGoal = null;
            ApplyZoomAt(goal, _zoomAnchor);
            return;
        }

        _zoomGoal = goal;
        _zoomLastFrameTimestamp = Stopwatch.GetTimestamp();
        RequestZoomFrame();
    }

    public void SmoothZoomToFit()
    {
        _zoomGoal = null;
        _panelIndex = -1;
        TweenTo(ZoomPanMath.FitZoom, 0, 0);
        UpdatePartLabel();
    }

    private void RequestZoomFrame()
    {
        if (_zoomFrameRequested || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _zoomFrameRequested = true;
        top.RequestAnimationFrame(_ => OnZoomFrame());
    }

    private void OnZoomFrame()
    {
        _zoomFrameRequested = false;
        if (_zoomGoal is not { } goal)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        double dt = Math.Clamp(Stopwatch.GetElapsedTime(_zoomLastFrameTimestamp, now).TotalSeconds, 0, 0.1);
        _zoomLastFrameTimestamp = now;

        double next = StepZoomTowards(ZoomLevel, goal, dt);
        bool arrived = Math.Abs(Math.Log(next) - Math.Log(goal)) < 1e-9;
        ApplyZoomAt(next, _zoomAnchor);

        if (arrived && _zoomGoal == goal)
        {
            _zoomGoal = null;
        }
        else if (_zoomGoal is not null)
        {
            RequestZoomFrame();
        }
    }

    internal static double StepZoomTowards(double current, double goal, double seconds)
    {
        double logCurrent = Math.Log(current);
        double logGoal = Math.Log(goal);
        double remaining = logGoal - logCurrent;
        if (Math.Abs(remaining) < ZoomSnapLog)
        {
            return goal;
        }

        double share = 1 - Math.Exp(-Math.Max(seconds, 0) / ZoomSmoothingSeconds);
        return Math.Exp(logCurrent + (remaining * share));
    }

    internal void CompleteZoomForTest()
    {
        if (_zoomGoal is { } goal)
        {
            _zoomGoal = null;
            ApplyZoomAt(goal, _zoomAnchor);
        }
    }

    private void ApplyZoomAt(double newZoom, Point anchor)
    {
        _zoomApplying = true;
        try
        {
            if (IsContinuous)
            {
                double crossAxisPan = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? PanOffsetX : PanOffsetY;
                var (newScrollOffset, newCrossAxisPan) = ReaderLayoutModel.ComputeContinuousZoomAnchor(
                    EstimatedPageSizes(), ScrollOffset, ZoomLevel, crossAxisPan, Bounds.Size, ContinuousAxis,
                    anchor, newZoom, ContinuousMainAxisGap, IsContinuousReversed);

                ZoomLevel = newZoom;
                ScrollOffset = ClampScrollOffset(newScrollOffset);
                if (ContinuousAxis == ReaderLayoutModel.Axis.Vertical)
                {
                    PanOffsetX = ClampContinuousCrossAxisPan(newCrossAxisPan);
                }
                else
                {
                    PanOffsetY = ClampContinuousCrossAxisPan(newCrossAxisPan);
                }

                return;
            }

            if (Page is null)
            {
                ZoomLevel = newZoom;
                return;
            }

            var (x, y) = ZoomPanMath.PanToKeepPointFixed(Bounds.Size, EffectivePixelSize(), ZoomLevel, new Point(PanOffsetX, PanOffsetY), anchor, newZoom, FitMode, FitOnlyIfOversized);
            ZoomLevel = newZoom;
            PanOffsetX = x;
            PanOffsetY = y;
        }
        finally
        {
            _zoomApplying = false;
        }
    }

    private const double WheelEdgeQuietMs = 350;

    private const double KeyEdgeQuietMs = 120;

    private long _lastWheelTimestamp;
    private long _lastArrowTimestamp;

    private bool GuidedSteps => GuidedActive && !_viewDirty;

    private static bool NoteInput(ref long lastTimestamp, double quietMs)
    {
        long now = Stopwatch.GetTimestamp();
        bool quiet = lastTimestamp == 0 || Stopwatch.GetElapsedTime(lastTimestamp, now).TotalMilliseconds >= quietMs;
        lastTimestamp = now;
        return quiet;
    }

    private bool TryPanPaged(double dx, double dy)
    {
        var (x, y) = ZoomPanMath.ClampPan(Bounds.Size, EffectivePixelSize(), ZoomLevel, PanOffsetX + dx, PanOffsetY + dy, FitMode, FitOnlyIfOversized);
        if (Math.Abs(x - PanOffsetX) < 0.01 && Math.Abs(y - PanOffsetY) < 0.01)
        {
            return false;
        }

        PanOffsetX = x;
        PanOffsetY = y;
        return true;
    }

    private void PanOrTurnFromKey(double dx, double dy)
    {
        bool quiet = NoteInput(ref _lastArrowTimestamp, KeyEdgeQuietMs);
        if (TryPanPaged(dx, dy) || !quiet)
        {
            return;
        }

        if (dx != 0)
        {
            ExecuteTurn(forward: dx < 0);
        }
        else if (IsPagedVertical)
        {
            ExecuteTurn(forward: dy < 0);
        }
        else
        {
            ExecuteReadingOrderTurn(forward: dy < 0);
        }
    }
}
