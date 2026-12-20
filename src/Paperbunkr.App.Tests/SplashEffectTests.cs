using System.Runtime.CompilerServices;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Splash;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;

namespace Paperbunkr.App.Tests;

public class SplashEffectTests
{
    [Theory]
    [InlineData("dots")]
    [InlineData("ticker")]
    [InlineData("arcade-grid")]
    [InlineData("blueprint-draft")]
    [InlineData("matrix-rain")]
    [InlineData("screentone-impact")]
    [InlineData("kraft-fiber")]
    [InlineData("golden-sunburst")]
    [InlineData("crimson-ink")]
    [InlineData("risograph-register")]
    [InlineData("dune-heat")]
    [InlineData("reading-lamplight")]
    [InlineData("abyss-current")]
    [InlineData("tokyo-neon")]
    [InlineData("sunset-marquee")]
    [InlineData("canopy-leaves")]
    [InlineData("nordic-snow")]
    [InlineData("graphite-hatch")]
    [InlineData("windows-ribbon")]
    [InlineData("daylight-paper")]
    [InlineData("colorblind-signal")]
    [InlineData("contrast-hardline")]
    public void AThemePersonality_SelectsItsNamedSplashEffect(string effect) =>
        Assert.Equal(effect, ThemeService.EffectFor(new ThemePersonality { SplashEffect = effect }));

    [Fact]
    public void EveryBuiltInTheme_HasAnIndividualSplashSignature()
    {
        string skins = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(TestFile())!, "..", "Paperbunkr.App", "Assets", "Skins"));
        var effects = new List<string>();
        foreach (string key in ThemeCatalog.BuiltInKeys)
        {
            string json = File.ReadAllText(Path.Combine(skins, key, "theme.json"));
            var document = ThemeDocumentParser.Parse(json, key, new List<ThemeDiagnostic>());
            Assert.NotNull(document);
            var resolved = ThemeResolver.Resolve(document!, document!.DefaultVariant.Id);
            effects.Add(ThemeService.EffectFor(resolved));
        }

        Assert.Equal(ThemeCatalog.BuiltInKeys.Count, effects.Count);
        Assert.Equal(effects.Count, effects.Distinct(StringComparer.Ordinal).Count());
    }

    private static string TestFile([CallerFilePath] string file = "") => file;

    [Fact]
    public void TheEffect_SurvivesTheSnapshotFile_AndAnOldFileFallsBackToDots()
    {
        var palette = SplashPalette.Default with { Effect = "tokyo-neon" };
        var snapshot = new SplashThemeSnapshot(Paperbunkr.Data.Entities.ThemeAutoMode.Off, 20, 7, palette, null, null);

        string json = SplashThemeStore.Serialize(snapshot);
        var parsed = SplashThemeStore.Parse(json);
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        node["current"]!.AsObject().Remove("effect");
        var old = SplashThemeStore.Parse(node.ToJsonString());

        Assert.Equal("tokyo-neon", parsed!.Current.Effect);
        Assert.Equal("dots", old!.Current.Effect);
    }
}
