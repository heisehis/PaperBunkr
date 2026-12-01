using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public sealed class AnimatedStackPanel : StackPanel
{
    private Dictionary<Control, double> _lastArrangedY = new();

    protected override Size ArrangeOverride(Size finalSize)
    {
        var previous = _lastArrangedY;
        var result = base.ArrangeOverride(finalSize);
        var current = new Dictionary<Control, double>();

        if (!MotionPolicy.AllowsMotion(MotionRole.Replace))
        {
            foreach (var child in Children)
            {
                current[child] = child.Bounds.Y;
            }

            _lastArrangedY = current;
            return result;
        }

        foreach (var child in Children)
        {
            double newY = child.Bounds.Y;
            if (previous.TryGetValue(child, out var oldY) && oldY != newY)
            {
                double delta = oldY - newY;
                var builder = new TransformOperations.Builder(1);
                builder.AppendTranslate(0, delta);
                child.RenderTransform = builder.Build();

                Avalonia.Threading.Dispatcher.UIThread.Post(() => child.RenderTransform = TransformOperations.Identity);
            }

            current[child] = newY;
        }

        _lastArrangedY = current;
        return result;
    }
}
