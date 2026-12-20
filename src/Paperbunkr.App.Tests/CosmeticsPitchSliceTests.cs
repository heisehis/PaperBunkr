using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Paperbunkr.App.Services.Splash;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class CosmeticsPitchSliceTests
{
    [Fact]
    public void Mosaic_NoCovers_IsEmpty()
        => Assert.Empty(ReadingListCoverMosaic.PickCoverKeys(Array.Empty<string>()));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Mosaic_OneOrTwoCovers_StaysASingleFirstCover(int count)
    {
        var keys = Enumerable.Range(1, count).Select(i => $"k{i}").ToList();

        Assert.Equal(new[] { "k1" }, ReadingListCoverMosaic.PickCoverKeys(keys));
    }

    [Fact]
    public void Mosaic_ThreeCovers_RepeatsTheFirstToFillTheGrid()
        => Assert.Equal(new[] { "a", "b", "c", "a" }, ReadingListCoverMosaic.PickCoverKeys(new[] { "a", "b", "c" }));

    [Fact]
    public void Mosaic_FourOrMoreCovers_UsesTheFirstFourInOrder()
        => Assert.Equal(new[] { "a", "b", "c", "d" }, ReadingListCoverMosaic.PickCoverKeys(new[] { "a", "b", "c", "d", "e", "f" }));

    private static TimelineIssueCard Card(bool unread) => new()
    {
        IssueId = 1, Title = "T", SeriesName = "S", IsUnread = unread, IsReducedConfidence = false, CoverBrush = Brushes.Black,
    };

    [Fact]
    public void TimelineSection_HasUnread_TracksItsIssues()
    {
        var section = new TimelineSectionViewModel { Label = "Modern" };
        Assert.False(section.HasUnread);

        section.Issues.Add(Card(unread: false));
        Assert.False(section.HasUnread);

        section.Issues.Add(Card(unread: true));
        Assert.True(section.HasUnread);
    }

    [Fact]
    public void AmbientDots_StayWithinWrapBounds_AtAnyTime()
    {
        const double w = 480, h = 340;
        for (int i = 0; i < AmbientDotsOverlay.DotCount; i++)
        {
            foreach (double t in new[] { 0.0, 1.0, 7.5, 60.0, 3600.0 })
            {
                var (center, radius, opacity) = AmbientDotsOverlay.DotAt(i, t, w, h);

                Assert.InRange(center.Y, -12.001, h + 12.001);
                Assert.InRange(center.X, -6.001, w + 6.001);
                Assert.InRange(radius, 1, 2.6);
                Assert.InRange(opacity, 0.06, 0.18);
            }
        }
    }

    [Fact]
    public void AmbientDots_DriftUpward_OverTime()
    {
        for (int i = 0; i < AmbientDotsOverlay.DotCount; i++)
        {
            var early = AmbientDotsOverlay.DotAt(i, 2.0, 480, 340).Center.Y;
            var later = AmbientDotsOverlay.DotAt(i, 2.5, 480, 340).Center.Y;

            Assert.True(later < early || later - early > 200, $"dot {i} should rise (or have just wrapped)");
        }
    }

    [Fact]
    public void Splash_StartsAmbientDots_OnlyWhenMotionAllowedAndEnabled()
    {
        Assert.True(AmbientRunningWhileOpen(reducedMotion: false, ambient: true));
        Assert.False(AmbientRunningWhileOpen(reducedMotion: false, ambient: false), "preference off");
        Assert.False(AmbientRunningWhileOpen(reducedMotion: true, ambient: true), "reduced motion always wins");
    }

    [Fact]
    public void Splash_StopsAmbientDots_WhenItFadesOut()
    {
        var window = new SplashWindow(reducedMotion: false, ambientMotionEnabled: true, SplashPalette.Default) { DataContext = new SplashViewModel() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var dots = window.FindControl<AmbientDotsOverlay>("AmbientDots")!;
        Assert.True(dots.IsRunning);

        _ = window.FadeOutAndCloseAsync();
        Assert.False(dots.IsRunning);
        window.Close();
    }

    private static bool AmbientRunningWhileOpen(bool reducedMotion, bool ambient)
    {
        var window = new SplashWindow(reducedMotion, ambient, SplashPalette.Default) { DataContext = new SplashViewModel() };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        bool running = window.FindControl<AmbientDotsOverlay>("AmbientDots")!.IsRunning;
        window.Close();
        return running;
    }
}
