using System;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class ReleaseVersionTests
{
    [Theory]
    [InlineData("0.3.0-beta", 0, 3, 0)]
    [InlineData("0.1.1-alpha", 0, 1, 1)]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("2.0", 2, 0, 0)]
    [InlineData("0.3.0.0+abcdef", 0, 3, 0)]
    [InlineData(" 0.3.0-beta ", 0, 3, 0)]
    public void TryParseHeading_ParsesCoreVersion_DroppingSuffix(string input, int maj, int min, int build)
    {
        Assert.True(ReleaseVersion.TryParseHeading(input, out var v));
        Assert.Equal(new Version(maj, min, build), v);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("garbage")]
    [InlineData("-beta")]
    [InlineData("v1")]
    public void TryParseHeading_ReturnsFalse_ForUnparseable(string? input)
    {
        Assert.False(ReleaseVersion.TryParseHeading(input, out _));
    }

    [Theory]
    [InlineData("0.3.0.0", "0.2.0.0", true)]
    [InlineData("0.3.1.0", "0.3.0.0", true)]
    [InlineData("1.0.0.0", "0.9.9.0", true)]
    [InlineData("0.3.0.0", "0.3.0.0", false)]
    [InlineData("0.2.0.0", "0.3.0.0", false)]
    [InlineData("0.3.0.5", "0.3.0.0", false)]
    public void IsNewerThan_ComparesFirstThreeComponentsOnly(string candidate, string baseline, bool expected)
    {
        Assert.Equal(expected, ReleaseVersion.IsNewerThan(Version.Parse(candidate), Version.Parse(baseline)));
    }

    [Fact]
    public void DisplayString_IsThreePartPlusBetaSuffix()
    {
        var v = ReleaseVersion.Current;
        Assert.Equal($"{v.Major}.{v.Minor}.{v.Build}-beta", ReleaseVersion.DisplayString);
        Assert.DoesNotContain("..", ReleaseVersion.DisplayString);
    }

    [Fact]
    public void BuildMetadata_IsAlwaysStampedOnABuiltAssembly()
    {
        Assert.False(string.IsNullOrEmpty(ReleaseVersion.BuildMetadata));
        Assert.DoesNotContain('+', ReleaseVersion.BuildMetadata!);
    }

    [Fact]
    public void DisplayStringWithBuild_ExtendsDisplayStringWithThePlusLabel()
    {
        string full = ReleaseVersion.DisplayStringWithBuild;
        Assert.StartsWith(ReleaseVersion.DisplayString, full);
        if (ReleaseVersion.BuildMetadata is { Length: > 0 } meta)
        {
            Assert.Equal($"{ReleaseVersion.DisplayString}+{meta}", full);
        }
    }

    [Fact]
    public void TryParseHeading_IgnoresBuildMetadata()
    {
        Assert.True(ReleaseVersion.TryParseHeading("0.3.0-beta+9cc0b62", out var v));
        Assert.Equal(new Version(0, 3, 0), v);
    }
}
