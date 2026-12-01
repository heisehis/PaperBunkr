using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public class TitleNormalizerTests
{
    [Fact]
    public void NamesMatch_ExactCaseInsensitive_ShortCircuitsBeforeLooserTiers()
    {
        Assert.True(TitleNormalizer.NamesMatch("Batman", "batman"));
    }

    [Theory]
    [InlineData("Cataclysm: The Ultimates", "Cataclysm - The Ultimates")]
    [InlineData("Cataclysm: The Ultimates", "Cataclysm – The Ultimates")]
    [InlineData("Cataclysm: The Ultimates", "Cataclysm — The Ultimates")]
    [InlineData("Batman & Robin", "Batman and Robin")]
    public void NamesMatch_PunctuationVariants_FoldViaStripDownTier(string a, string b)
    {
        Assert.True(TitleNormalizer.NamesMatch(a, b, ignoreVolume: false));
    }

    [Fact]
    public void NamesMatch_UnrelatedNames_DoNotMatch()
    {
        Assert.False(TitleNormalizer.NamesMatch("Batman", "Superman"));
    }

    [Fact]
    public void NamesMatch_IgnoreVolumeTrue_FoldsVolumeSuffix()
    {
        Assert.True(TitleNormalizer.NamesMatch("X-Men Vol. 2", "X-Men v2", ignoreVolume: true));
    }

    [Fact]
    public void NamesMatch_IgnoreVolumeFalse_SkipsVolumeTier()
    {
        Assert.True(TitleNormalizer.NamesMatch("X-Men Vol. 2", "XMen Vol 2", ignoreVolume: false));
    }

    [Fact]
    public void StripDown_MatchesCeRxSpecialShape_StripsNonAlphanumericAndTheAnd()
    {
        Assert.Equal("cataclysmultimates", TitleNormalizer.StripDown("Cataclysm: The Ultimates").ToLowerInvariant());
        Assert.Equal("batmanrobin", TitleNormalizer.StripDown("Batman & Robin").ToLowerInvariant());
        Assert.Equal("batmanrobin", TitleNormalizer.StripDown("Batman and Robin").ToLowerInvariant());
    }

    [Fact]
    public void StripDown_DocumentedFalsePositiveRisk_TheBatmanFoldsWithBatman()
    {
        Assert.Equal(TitleNormalizer.StripDown("Batman"), TitleNormalizer.StripDown("The Batman"));
    }
}
