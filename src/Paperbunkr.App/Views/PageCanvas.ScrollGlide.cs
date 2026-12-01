using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Views;

public partial class PageCanvas
{
    internal const double ScrollSmoothingSeconds = 0.07;

    internal const double GlideJumpViewports = 3;

    private double? _scrollGoal;
    private (double From, double To, long Start, double Seconds)? _scrollTween;
    private bool _scrollFrameRequested;
    private bool _scrollApplying;
    private long _scrollLastFrameTimestamp;

    internal double? ScrollGoal => _scrollGoal ?? _scrollTween?.To;

    private static bool CanGlide() => MotionPolicy.AllowsMotion(MotionRole.Travel);

    internal static double StepScrollTowards(double current, double goal, double seconds)
    {
        double remaining = goal - current;
        if (Math.Abs(remaining) < 0.5)
        {
            return goal;
        }

        double share = 1 - Math.Exp(-Math.Max(seconds, 0) / ScrollSmoothingSeconds);
        return current + (remaining * share);
    }

    internal static double? JumpGlideSeconds(double distance, double viewport)
    {
        if (viewport <= 0)
        {
            return null;
        }

        double screens = Math.Abs(distance) / viewport;
        return screens > GlideJumpViewports ? null : Math.Min(0.22 + (0.06 * screens), 0.40) * MotionPolicy.TimeScale;
    }

    private bool TryGlideWheel(double proposedFromGoal)
    {
        if (!CanGlide() || TopLevel.GetTopLevel(this) is null)
        {
            _scrollGoal = null;
            return false;
        }

        _scrollTween = null;
        _scrollGoal = ClampScrollOffset(proposedFromGoal);
        _scrollLastFrameTimestamp = Stopwatch.GetTimestamp();
        RequestScrollFrame();
        return true;
    }

    private void GlideOrJumpTo(double target)
    {
        target = ClampScrollOffset(target);
        double viewport = ContinuousAxis == ReaderLayoutModel.Axis.Vertical ? Bounds.Height : Bounds.Width;
        double distance = target - ScrollOffset;
        _scrollGoal = null;

        if (!CanGlide() || TopLevel.GetTopLevel(this) is null || Math.Abs(distance) < 0.5)
        {
            _scrollTween = null;
            ApplyScroll(target);
            return;
        }

        if (JumpGlideSeconds(distance, viewport) is { } seconds)
        {
            _scrollTween = (ScrollOffset, target, Stopwatch.GetTimestamp(), seconds);
            RequestScrollFrame();
            return;
        }

        _scrollTween = null;
        ApplyScroll(target);
        Replace.Play(this);
    }

    private void RequestScrollFrame()
    {
        if (_scrollFrameRequested || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _scrollFrameRequested = true;
        top.RequestAnimationFrame(_ => OnScrollFrame());
    }

    private void OnScrollFrame()
    {
        _scrollFrameRequested = false;
        long now = Stopwatch.GetTimestamp();

        if (_scrollTween is { } tween)
        {
            double t = Math.Clamp(Stopwatch.GetElapsedTime(tween.Start, now).TotalSeconds / Math.Max(tween.Seconds, 0.001), 0, 1);
            double eased = t < 0.5 ? 4 * t * t * t : 1 - (Math.Pow((-2 * t) + 2, 3) / 2);
            ApplyScroll(tween.From + ((tween.To - tween.From) * eased));
            if (t >= 1)
            {
                _scrollTween = null;
            }
            else
            {
                RequestScrollFrame();
            }

            return;
        }

        if (_scrollGoal is not { } goal)
        {
            return;
        }

        double dt = Math.Clamp(Stopwatch.GetElapsedTime(_scrollLastFrameTimestamp, now).TotalSeconds, 0, 0.1);
        _scrollLastFrameTimestamp = now;
        double next = StepScrollTowards(ScrollOffset, goal, dt);
        ApplyScroll(next);
        if (next == goal)
        {
            _scrollGoal = null;
        }
        else
        {
            RequestScrollFrame();
        }
    }

    private void ApplyScroll(double value)
    {
        _scrollApplying = true;
        try
        {
            ScrollOffset = value;
        }
        finally
        {
            _scrollApplying = false;
        }
    }

    private void CancelScrollGlideUnlessOwn()
    {
        if (!_scrollApplying)
        {
            _scrollGoal = null;
            _scrollTween = null;
        }
    }

    internal void CompleteScrollGlideForTest()
    {
        if (ScrollGoal is { } goal)
        {
            _scrollGoal = null;
            _scrollTween = null;
            ApplyScroll(goal);
        }
    }
}
