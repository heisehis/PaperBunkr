using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Views;

public static class CardGlide
{
    private static IDisposable? s_clear;

    public static int Arm(Control region)
    {
        if (!MotionPolicy.AllowsMotion(MotionRole.Replace) && !MotionPolicy.AllowsMotion(MotionRole.Travel))
        {
            return 0;
        }

        var hosts = Hosts(region);
        foreach (var host in hosts)
        {
            if (ElementComposition.GetElementVisual(host) is not { } visual)
            {
                continue;
            }

            var offset = visual.Compositor.CreateVector3KeyFrameAnimation();
            offset.Target = "Offset";
            offset.InsertExpressionKeyFrame(1f, "this.FinalValue");
            offset.Duration = TimeSpan.FromMilliseconds(380);
            var group = visual.Compositor.CreateImplicitAnimationCollection();
            group["Offset"] = offset;
            visual.ImplicitAnimations = group;
        }

        s_clear?.Dispose();
        s_clear = DispatcherTimer.RunOnce(() => Disarm(region), TimeSpan.FromMilliseconds(700));
        return hosts.Count;
    }

    private static void Disarm(Control region)
    {
        foreach (var host in Hosts(region))
        {
            if (ElementComposition.GetElementVisual(host) is { } visual)
            {
                visual.ImplicitAnimations = null;
            }
        }
    }

    private static List<Control> Hosts(Control region) =>
        region.GetVisualDescendants().OfType<Button>()
            .Where(b => b.Classes.Contains("card") && b.IsEffectivelyVisible)
            .Select(b => b.GetVisualParent() as Control)
            .Where(c => c is not null)
            .Select(c => c!)
            .ToList();
}
