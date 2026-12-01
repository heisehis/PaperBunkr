using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class StatusBadgeTests
{
    [Theory]
    [InlineData(StatusBadgeVariant.Read, true, false, false)]
    [InlineData(StatusBadgeVariant.InProgress, false, true, false)]
    [InlineData(StatusBadgeVariant.New, false, false, true)]
    public void Variant_SetsExactlyOneFlag(StatusBadgeVariant variant, bool expectedRead, bool expectedInProgress, bool expectedNew)
    {
        var badge = new StatusBadge { Variant = variant };

        Assert.Equal(expectedRead, badge.IsRead);
        Assert.Equal(expectedInProgress, badge.IsInProgress);
        Assert.Equal(expectedNew, badge.IsNew);
    }

    [Fact]
    public void DefaultVariant_IsReadWithoutExplicitlySettingIt()
    {
        var badge = new StatusBadge();

        Assert.True(badge.IsRead);
        Assert.False(badge.IsInProgress);
        Assert.False(badge.IsNew);
    }

    [Fact]
    public void ChangingVariant_UpdatesTheFlags()
    {
        var badge = new StatusBadge { Variant = StatusBadgeVariant.Read };
        Assert.True(badge.IsRead);

        badge.Variant = StatusBadgeVariant.New;

        Assert.False(badge.IsRead);
        Assert.True(badge.IsNew);
    }
}
