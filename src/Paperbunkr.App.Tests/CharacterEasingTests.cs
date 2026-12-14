using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Tests;

public class CharacterEasingTests
{
    [Fact]
    public void Stepped_JumpsInQuarters_AndEndsAtOne()
    {
        var easing = CharacterEasing.Standard("stepped");

        Assert.Equal(0, easing.Ease(0.1));
        Assert.Equal(0.25, easing.Ease(0.3));
        Assert.Equal(0.75, easing.Ease(0.99));
        Assert.Equal(1, easing.Ease(1));
    }

    [Theory]
    [InlineData("spring")]
    [InlineData("linear")]
    [InlineData("slam")]
    [InlineData("draw")]
    [InlineData("stepped")]
    public void EveryCharacter_StartsAtZeroAndEndsAtOne(string character)
    {
        foreach (var easing in new[] { CharacterEasing.Standard(character), CharacterEasing.Move(character) })
        {
            Assert.Equal(0, easing.Ease(0), 3);
            Assert.Equal(1, easing.Ease(1), 3);
        }
    }

    [Fact]
    public void Linear_IsTheIdentity() => Assert.Equal(0.4, CharacterEasing.Standard("linear").Ease(0.4), 6);
}

public class ThemedEasingTests
{
    [Fact]
    public void ThemedEasing_FollowsTheActiveCharacter()
    {
        var easing = new ThemedEasing();
        var previous = MotionPolicy.Character;
        try
        {
            MotionPolicy.SetCharacter("stepped");
            Assert.Equal(0.25, easing.Ease(0.3));
            MotionPolicy.SetCharacter("linear");
            Assert.Equal(0.3, easing.Ease(0.3), 6);
            MotionPolicy.SetCharacter("spring");
            Assert.True(easing.Ease(0.3) > 0.3);
        }
        finally
        {
            MotionPolicy.SetCharacter(previous);
        }
    }
}
