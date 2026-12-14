using Paperbunkr.App.Theming;

namespace Paperbunkr.App.Tests.Theming;

public class ThemePersonalityTests
{
    private static ResolvedTheme Resolve(string baseBody)
    {
        string json = "{ \"schemaVersion\": 3, \"id\": \"org.test.p\", \"name\": \"P\", \"base\": { \"palette\": { \"canvas\": \"#101010\", \"ink\": \"#EEEEEE\", \"accent\": \"#55AAFF\" }" + baseBody + " } }";
        var diagnostics = new List<ThemeDiagnostic>();
        var document = ThemeDocumentParser.Parse(json, "p", diagnostics);
        Assert.NotNull(document);
        return ThemeResolver.Resolve(document!, null, null, new ThemeEnvironment());
    }

    [Fact]
    public void ATheme_WithNoPersonality_ResolvesToTheDefaultLook()
    {
        var personality = ThemePersonality.FromResolved(Resolve(string.Empty));

        Assert.True(personality.IsDefault);
        Assert.Empty(personality.Issues);
        Assert.Empty(personality.Classes);
    }

    [Fact]
    public void Presets_AreReadFromThePersonalityBlock()
    {
        var personality = ThemePersonality.FromResolved(Resolve(
            ", \"personality\": { \"chrome\": { \"rail\": \"top\", \"header\": \"masthead\", \"stage\": \"front-page\", \"dialog\": \"sheet\" }, \"cover\": { \"frame\": \"dashed-marks\", \"artFilter\": \"grayscale\" }, \"grid\": { \"columns\": 10 }, \"icon\": { \"weight\": 1 }, \"type\": { \"caps\": \"upper\", \"tracking\": 1.5 }, \"motion\": { \"character\": \"stepped\" }, \"ambient\": { \"kind\": \"halftone\" }, \"ring\": { \"style\": \"pixel\" }, \"progress\": { \"form\": \"segmented\" } }"));

        Assert.Equal("top", personality.Rail);
        Assert.Equal("masthead", personality.Header);
        Assert.Equal("front-page", personality.Stage);
        Assert.Equal("sheet", personality.Dialog);
        Assert.Equal("dashed-marks", personality.CoverFrame);
        Assert.Equal("grayscale", personality.CoverArtFilter);
        Assert.Equal(10, personality.GridColumns);
        Assert.Equal(1.0, personality.IconWeight);
        Assert.Equal("upper", personality.TypeCaps);
        Assert.Equal(1.5, personality.TypeTracking);
        Assert.Equal("stepped", personality.MotionCharacter);
        Assert.Equal("halftone", personality.Ambient);
        Assert.Equal("pixel", personality.Ring);
        Assert.Equal("segmented", personality.Progress);
        Assert.Empty(personality.Issues);
        Assert.Contains("pbRailTop", personality.Classes);
        Assert.Contains("pbCoverDashedMarks", personality.Classes);
        Assert.Contains("pbStageFrontPage", personality.Classes);
    }

    [Fact]
    public void AnUnknownPreset_FallsBackToTheDefault_AndSaysSo()
    {
        var personality = ThemePersonality.FromResolved(Resolve(", \"personality\": { \"chrome\": { \"rail\": \"diagonal\" }, \"icon\": { \"weight\": 9 }, \"grid\": { \"columns\": 99 } }"));

        Assert.Equal("left", personality.Rail);
        Assert.Equal(PersonalityAxes.MaxIconWeight, personality.IconWeight);
        Assert.Equal(0, personality.GridColumns);
        Assert.Equal(3, personality.Issues.Count);
    }

    [Fact]
    public void ASchemaTwoTheme_StillLoads_AndAFutureSchemaIsRefused()
    {
        var diagnostics = new List<ThemeDiagnostic>();

        var v2 = ThemeDocumentParser.Parse("""{ "schemaVersion": 2, "id": "org.test.v2", "name": "V2", "base": { "palette": { "canvas": "#101010", "ink": "#EEEEEE", "accent": "#55AAFF" } } }""", "v2", diagnostics);
        var future = ThemeDocumentParser.Parse("""{ "schemaVersion": 4, "name": "Future" }""", "future", diagnostics);

        Assert.NotNull(v2);
        Assert.Equal(2, v2!.SchemaVersion);
        Assert.Null(future);
        Assert.Contains(diagnostics, d => d.Code == ThemeDiagnosticCodes.UnsupportedSchema);
    }

    [Fact]
    public void EveryPersonalityRole_IsInTheVocabulary_WithADefault()
    {
        foreach (var role in ThemePersonality.Roles)
        {
            Assert.NotNull(ThemeVocabulary.Find(role.Path));
            Assert.NotNull(role.Derive);
        }
    }

    [Fact]
    public void TheRuntime_RaisesChangedOnlyWhenThePersonalityChanges()
    {
        PersonalityRuntime.Reset();
        int raised = 0;
        void Handler(ThemePersonality _) => raised++;
        PersonalityRuntime.Changed += Handler;
        try
        {
            PersonalityRuntime.Set(new ThemePersonality { Rail = "top" });
            PersonalityRuntime.Set(new ThemePersonality { Rail = "top" });
            PersonalityRuntime.Set(ThemePersonality.Default);

            Assert.Equal(2, raised);
        }
        finally
        {
            PersonalityRuntime.Changed -= Handler;
            PersonalityRuntime.Reset();
        }
    }
}
