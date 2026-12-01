namespace Paperbunkr.App.Controls;

public sealed class WheelScrollController
{
    private double? _target;
    private double _lastSet;

    public bool IsAnimating => _target is not null;

    public double? Target => _target;

    public void AddNotches(double notches, double currentOffset, double maxOffset)
    {
        double basis = _target ?? currentOffset;
        _target = WheelEasingMath.Retarget(basis, notches, maxOffset);
        _lastSet = currentOffset;
    }

    public double? Tick(double currentOffset, double dtSeconds, double maxOffset)
    {
        if (_target is not { } target)
        {
            return null;
        }

        if (WheelEasingMath.MovedExternally(_lastSet, currentOffset))
        {
            _target = null;
            return null;
        }

        target = System.Math.Min(target, System.Math.Max(0, maxOffset));
        double next = WheelEasingMath.Advance(currentOffset, target, dtSeconds);
        _lastSet = next;
        _target = next == target ? null : target;
        return next;
    }

    public void Cancel() => _target = null;
}
