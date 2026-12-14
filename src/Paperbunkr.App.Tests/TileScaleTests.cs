using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests;

public class TileScaleTests
{
    [Theory]
    [InlineData("Small", 0, 0.85)]
    [InlineData("Medium", 6, 1.0)]
    [InlineData("Large", 0, 1.2)]
    [InlineData("Theme default", 0, 1.0)]
    [InlineData("Theme default", 4, 1.3)]
    [InlineData("Theme default", 10, 0.8)]
    [InlineData("Theme default", 8, 1.0)]
    public void TheFactor_FollowsTheChoice_OrTheThemeColumns(string choice, int columns, double expected) =>
        Assert.Equal(expected, TileScale.Resolve(choice, columns), 3);
}
