using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

public class RouteIntentTests
{
    [Theory]
    [InlineData("home", "library", DrillTransitionKind.None, RouteIntent.Lateral)]
    [InlineData("library", "home", DrillTransitionKind.Push, RouteIntent.Lateral)]
    [InlineData("library", "detail", DrillTransitionKind.Push, RouteIntent.DrillIn)]
    [InlineData("detail", "library", DrillTransitionKind.Pop, RouteIntent.Back)]
    [InlineData("detail", "reader", DrillTransitionKind.Push, RouteIntent.Reader)]
    [InlineData("reader", "detail", DrillTransitionKind.Pop, RouteIntent.Reader)]
    [InlineData("detail", "library", DrillTransitionKind.None, RouteIntent.Neutral)]
    [InlineData("library", "compare", DrillTransitionKind.Push, RouteIntent.DrillIn)]
    public void ClassifiesTheChange(string from, string to, DrillTransitionKind pending, RouteIntent expected) =>
        Assert.Equal(expected, MainViewModel.ComputeRouteIntent(from, to, pending));
}
