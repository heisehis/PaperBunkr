using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Splash;
using Paperbunkr.App.Theming;

namespace Paperbunkr.App.Tests;

public class SplashEffectTests
{
    [Theory]
    [InlineData("front-page", "ticker")]
    [InlineData("cabinet", "arcade")]
    [InlineData("drawing", "compass")]
    [InlineData("terminal", "rain")]
    [InlineData("panel", "speed")]
    [InlineData("flat", "dots")]
    public void TheStagePreset_PicksTheSplashEffect(string stage, string effect) =>
        Assert.Equal(effect, ThemeService.EffectFor(new ThemePersonality { Stage = stage }));

    [Fact]
    public void TheEffect_SurvivesTheSnapshotFile_AndAnOldFileFallsBackToDots()
    {
        var palette = SplashPalette.Default with { Effect = "rain" };
        var snapshot = new SplashThemeSnapshot(Paperbunkr.Data.Entities.ThemeAutoMode.Off, 20, 7, palette, null, null);

        string json = SplashThemeStore.Serialize(snapshot);
        var parsed = SplashThemeStore.Parse(json);
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        node["current"]!.AsObject().Remove("effect");
        var old = SplashThemeStore.Parse(node.ToJsonString());

        Assert.Equal("rain", parsed!.Current.Effect);
        Assert.Equal("dots", old!.Current.Effect);
    }
}
