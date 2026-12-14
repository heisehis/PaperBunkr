using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media.Transformation;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;
using static Paperbunkr.App.Tests.Theming.FoundationStyleTests;

namespace Paperbunkr.App.Tests.Controls;

[Collection(nameof(AvaloniaTestCollection))]
public class RouteHostTests
{
    private sealed class ScreenA { }
    private sealed class ScreenB { }
    private sealed class ScreenC { }
    private sealed class ReaderLike : ITransientScreen { }

    private sealed class Cancellation : IDisposable
    {
        public bool Cancelled { get; private set; }

        public void Dispose() => Cancelled = true;
    }

    private readonly List<(Action Run, Cancellation Token)> _scheduled = new();
    private int _builtA;
    private int _builtReader;

    private void With(MotionPreferenceMode mode, Action<Window, RouteHost> body)
    {
        WithFoundation("default", () =>
        {
            var previous = MotionPolicy.Preference;
            var previousSchedule = RouteHost.ScheduleAfter;
            MotionPolicy.SetPreference(mode);
            RouteHost.ScheduleAfter = (run, _) =>
            {
                var token = new Cancellation();
                _scheduled.Add((run, token));
                return token;
            };
            try
            {
                var host = new RouteHost();
                host.DataTemplates.Add(new FuncDataTemplate<ScreenA>((_, _) => { _builtA++; return new Border(); }));
                host.DataTemplates.Add(new FuncDataTemplate<ScreenB>((_, _) => new ScrollViewer
                {
                    Height = 100,
                    Content = new Border { Height = 2000 },
                }));
                host.DataTemplates.Add(new FuncDataTemplate<ReaderLike>((_, _) => { _builtReader++; return new Border(); }));
                var window = Host(host);
                body(window, host);
                window.Close();
            }
            finally
            {
                RouteHost.ScheduleAfter = previousSchedule;
                MotionPolicy.SetPreference(previous);
            }
        });
    }

    private void ElapseAll()
    {
        foreach (var (run, token) in _scheduled.ToList())
        {
            if (!token.Cancelled)
            {
                run();
            }
        }

        _scheduled.Clear();
    }

    [Fact]
    public void AScreenViewIsBuiltOnce_AndReusedOnReturn()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            var a = new ScreenA();
            host.Content = a;
            var first = host.ViewFor(a);
            host.Content = new ScreenB();
            ElapseAll();
            host.Content = a;
            ElapseAll();

            Assert.Equal(1, _builtA);
            Assert.Same(first, host.ViewFor(a));
            Assert.Single(host.Children, c => c.IsVisible);
            Assert.True(RouteHost.GetIsScreenShowing(first!));
        });
    }

    [Fact]
    public void AHiddenScreen_GivesUpItsSharedElementKeys_AndTakesThemBackWhenShown()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            var key = $"cover:route-test-{Guid.NewGuid():N}";
            var cover = new Border { Width = 10, Height = 10 };
            host.DataTemplates.Insert(0, new FuncDataTemplate<ScreenC>((_, _) =>
            {
                SharedElement.SetKey(cover, key);
                return new Border { Child = cover };
            }));
            var c = new ScreenC();
            host.Content = c;
            Assert.Same(cover, Paperbunkr.App.Services.SharedElementTransitionService.Shared.RegisteredElement(key));

            host.Content = new ScreenB();
            ElapseAll();
            Assert.Null(Paperbunkr.App.Services.SharedElementTransitionService.Shared.RegisteredElement(key));

            host.Content = c;
            Assert.Same(cover, Paperbunkr.App.Services.SharedElementTransitionService.Shared.RegisteredElement(key));
        });
    }

    [Fact]
    public void ATransientScreen_IsRemovedAfterItsExit()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            host.Content = new ReaderLike();
            var readerLayer = host.CurrentLayer!;
            host.Content = new ScreenA();
            ElapseAll();

            Assert.DoesNotContain(readerLayer, host.Children);
        });
    }

    [Fact]
    public void AKeptScreen_StaysAttachedButHidden_AndTellsItsContentItIsNotShowing()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            var a = new ScreenA();
            host.Content = a;
            var aView = host.ViewFor(a)!;
            var aLayer = host.CurrentLayer!;
            host.Content = new ScreenB();
            ElapseAll();

            Assert.Contains(aLayer, host.Children);
            Assert.False(aLayer.IsVisible);
            Assert.False(RouteHost.GetIsScreenShowing(aView));
            Assert.True(Avalonia.VisualTree.VisualExtensions.IsAttachedToVisualTree(aView));

            host.Content = a;
            Assert.True(aLayer.IsVisible);
            Assert.True(RouteHost.GetIsScreenShowing(aView));
            Assert.Same(aLayer, host.CurrentLayer);
        });
    }

    [Fact]
    public void OnlyTheMostRecentKeptScreens_StayAttached_AndAnOlderOneIsReusedWhenVisitedAgain()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            var screens = Enumerable.Range(0, RouteHost.KeptScreenLimit + 2).Select(_ => new ScreenA()).ToList();
            var layers = new List<Border>();
            foreach (var screen in screens)
            {
                host.Content = screen;
                layers.Add(host.CurrentLayer!);
                ElapseAll();
            }

            Assert.Equal(RouteHost.KeptScreenLimit + 1, host.Children.Count);
            Assert.DoesNotContain(layers[0], host.Children);
            Assert.All(layers.Skip(1), layer => Assert.Contains(layer, host.Children));

            var firstView = host.ViewFor(screens[0])!;
            host.Content = screens[0];
            ElapseAll();

            Assert.Same(layers[0], host.CurrentLayer);
            Assert.Same(firstView, host.ViewFor(screens[0]));
            Assert.True(RouteHost.GetIsScreenShowing(firstView));
            Assert.Equal(screens.Count, _builtA);
            Assert.DoesNotContain(layers[1], host.Children);
            Assert.Equal(RouteHost.KeptScreenLimit + 1, host.Children.Count);

            host.Content = screens[^1];
            ElapseAll();
            Assert.Contains(layers[0], host.Children);
            Assert.False(layers[0].IsVisible);
        });
    }

    [Fact]
    public void ATransientScreen_IsRebuiltOnEveryVisit()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            var reader = new ReaderLike();
            host.Content = reader;
            host.Content = new ScreenA();
            ElapseAll();
            host.Content = reader;
            ElapseAll();

            Assert.Equal(2, _builtReader);
        });
    }

    [Fact]
    public void TheLeavingScreen_StopsTakingInputAtOnce_AndIsHiddenAfterItsExit()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            host.Content = new ScreenA();
            var first = host.CurrentLayer!;
            host.Intent = RouteIntent.Lateral;
            host.Content = new ScreenB();

            Assert.Equal(2, host.Children.Count);
            Assert.Same(first, host.LeavingLayer);
            Assert.False(first.IsHitTestVisible);
            Assert.Equal(Avalonia.Input.KeyboardNavigationMode.None, Avalonia.Input.KeyboardNavigation.GetTabNavigation(first));

            ElapseAll();
            Assert.Single(host.Children, c => c.IsVisible);
            Assert.False(first.IsVisible);
            Assert.Null(host.LeavingLayer);
            Assert.True(first.IsHitTestVisible);
        });
    }

    [Fact]
    public void RapidNavigation_NeverStacksMoreThanTwoScreens_OrQueues()
    {
        With(MotionPreferenceMode.Full, (_, host) =>
        {
            var a = new ScreenA();
            var b = new ScreenB();
            host.Content = a;
            host.Content = b;
            host.Content = a;
            host.Content = b;

            Assert.True(host.Children.Count(c => c.IsVisible) <= 2);
            Assert.Same(host.ViewFor(b)!.Parent, host.CurrentLayer);
            Assert.All(host.Children, c => Assert.Same(host, c.Parent));
            ElapseAll();
            Assert.Single(host.Children, c => c.IsVisible);
            Assert.Equal(1, _builtA);
        });
    }

    [Fact]
    public void MotionOff_SwapsAtOnce_AndHidesTheOldScreen()
    {
        With(MotionPreferenceMode.Off, (_, host) =>
        {
            host.Content = new ScreenA();
            var first = host.CurrentLayer!;
            host.Content = new ScreenB();

            Assert.False(first.IsVisible);
            Assert.Equal(1.0, host.CurrentLayer!.Opacity);
            ElapseAll();
            Assert.Single(host.Children, c => c.IsVisible);
            Assert.False(RouteHost.GetIsScreenShowing(first));
        });
    }

    [Theory]
    [InlineData(RouteIntent.Lateral, "translateY(12px)")]
    [InlineData(RouteIntent.DrillIn, "scale(0.985)")]
    public void TheIntentPicksWhereTheNewScreenSettlesFrom(RouteIntent intent, string expected) =>
        Assert.Equal(TransformOperations.Parse(expected).Value, ((TransformOperations)RouteHost.StartTransform(intent, canMove: true)!).Value);

    [Theory]
    [InlineData(RouteIntent.Back)]
    [InlineData(RouteIntent.Reader)]
    [InlineData(RouteIntent.Neutral)]
    public void BackReaderAndNeutral_JustFadeTheNewScreenIn(RouteIntent intent) =>
        Assert.Null(RouteHost.StartTransform(intent, canMove: true));

    [Fact]
    public void Reduced_NeverMovesAScreen() =>
        Assert.Null(RouteHost.StartTransform(RouteIntent.Lateral, canMove: false));

    [Theory]
    [InlineData(RouteIntent.DrillIn, true)]
    [InlineData(RouteIntent.Back, false)]
    [InlineData(RouteIntent.Lateral, false)]
    public void AKeptView_StartsAtTheTopOnADrillIn_ButKeepsItsPlaceOnBackOrARailSwitch(RouteIntent intent, bool resetsToTop)
    {
        With(MotionPreferenceMode.Full, (window, host) =>
        {
            var a = new ScreenA();
            var b = new ScreenB();
            host.Content = b;
            RunLayout(window);
            var viewer = (ScrollViewer)host.ViewFor(b)!;
            viewer.Offset = new Avalonia.Vector(0, 500);
            host.Content = a;
            ElapseAll();

            host.Intent = intent;
            host.Content = b;
            RunLayout(window);

            Assert.Equal(resetsToTop ? 0 : 500, viewer.Offset.Y);
        });
    }
}
