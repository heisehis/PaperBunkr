using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class SplashWindowTests
{
    [Fact]
    public void Constructs_AndShows_WithoutThrowing_MotionOn()
    {
        var window = new SplashWindow(reducedMotion: false) { DataContext = new SplashViewModel() };

        window.Show();

        Assert.NotNull(window.FindControl<Image>("LogoImage"));
        window.Close();
    }

    [Fact]
    public void InstallsScaleTransformOnEmblem()
    {
        var window = new SplashWindow(reducedMotion: false) { DataContext = new SplashViewModel() };

        var logo = window.FindControl<Image>("LogoImage")!;
        Assert.IsType<ScaleTransform>(logo.RenderTransform);

        window.Close();
    }

    [Fact]
    public void ReducedMotion_SnapsEmblemVisible()
    {
        var window = new SplashWindow(reducedMotion: true) { DataContext = new SplashViewModel() };
        window.Show();

        var logo = window.FindControl<Image>("LogoImage")!;
        Assert.Equal(1d, logo.Opacity);

        window.Close();
    }
}
