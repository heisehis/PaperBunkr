using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class DogEarEligibilityTests
{
    [Fact]
    public void MultiPageFileWithNoCustomCover_AndNotMissing_IsEligible()
    {
        Assert.True(DogEarEligibility.IsEligible(pageCount: 2, fileIsMissing: false, hasCustomCover: false));
    }

    [Fact]
    public void SinglePage_IsNotEligible()
    {
        Assert.False(DogEarEligibility.IsEligible(pageCount: 1, fileIsMissing: false, hasCustomCover: false));
    }

    [Fact]
    public void UnknownPageCount_IsEligible_TheDecodeDecides()
    {
        Assert.True(DogEarEligibility.IsEligible(pageCount: null, fileIsMissing: false, hasCustomCover: false));
    }

    [Fact]
    public void MissingFile_IsNotEligible()
    {
        Assert.False(DogEarEligibility.IsEligible(pageCount: 5, fileIsMissing: true, hasCustomCover: false));
    }

    [Fact]
    public void CustomCoverOverride_IsNotEligible()
    {
        Assert.False(DogEarEligibility.IsEligible(pageCount: 5, fileIsMissing: false, hasCustomCover: true));
    }
}
