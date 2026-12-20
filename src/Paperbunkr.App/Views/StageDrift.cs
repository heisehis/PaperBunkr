using System;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Views;

internal static class StageDrift
{
    public static void Start(Control layer)
    {
        if (!MotionPolicy.AllowsContinuous() || ElementComposition.GetElementVisual(layer) is not { } visual)
        {
            return;
        }

        var drift = visual.Compositor.CreateVector3KeyFrameAnimation();
        drift.Target = "Translation";
        drift.InsertKeyFrame(0f, new System.Numerics.Vector3(0, 0, 0), new Avalonia.Animation.Easings.LinearEasing());
        drift.InsertKeyFrame(1f, new System.Numerics.Vector3(9, 9, 0), new Avalonia.Animation.Easings.LinearEasing());
        drift.Duration = TimeSpan.FromSeconds(2.4);
        drift.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("Translation", drift);
    }
}
