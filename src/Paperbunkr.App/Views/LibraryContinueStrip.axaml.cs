using System;
using System.Linq;
using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Paperbunkr.App.Theming.Motion;
using Avalonia.Interactivity;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class LibraryContinueStrip : UserControl
{
    public LibraryContinueStrip()
    {
        InitializeComponent();
        StageDotsLayer.AttachedToVisualTree += (_, _) => StartDrift();
        Cards.AddHandler(PointerPressedEvent, OnStagePointerPressedTunnel, RoutingStrategies.Tunnel);
    }

    private void StartDrift()
    {
        if (!MotionPolicy.AllowsContinuous() || ElementComposition.GetElementVisual(StageDotsLayer) is not { } visual)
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

    private void OnStagePointerPressedTunnel(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (e.Source is Avalonia.Visual visual
            && visual.GetSelfAndVisualAncestors().OfType<Border>().Any(b => b.Name == "StageDetails")
            && DataContext is LibraryScreenViewModel vm)
        {
            vm.ShowDetailsCommand.Execute(vm.ContinueHero);
            e.Handled = true;
        }
    }

    private void OnCardGotFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SeriesCardSample card } && DataContext is LibraryScreenViewModel vm)
        {
            vm.PreviewContinueCard(card);
        }
    }
}
