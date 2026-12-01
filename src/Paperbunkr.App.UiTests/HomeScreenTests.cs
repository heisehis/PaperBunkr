using FlaUI.Core.AutomationElements;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.UiTests;

public class HomeScreenTests : IDisposable
{
    private readonly AppFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private void Seed(Action<PaperbunkrDbContext> configure)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_fixture.DbPath}").Options;
        using var context = new PaperbunkrDbContext(options);
        configure(context);
        context.SaveChanges();
    }

    [Fact]
    public void App_LaunchesToHome_ByDefault()
    {
        var window = _fixture.Window;

        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeRailButton")));
        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeContinueReadingHeader")));
        Assert.Null(window.FindFirstDescendant(cf => cf.ByAutomationId("LibrarySearchBox")));
    }

    [Fact]
    public void HomeRailButton_NavigatesBackToHome_AfterLeavingIt()
    {
        var window = _fixture.Window;

        window.FindFirstDescendant(cf => cf.ByAutomationId("LibraryRailButton"))!.AsButton().Invoke();
        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("LibrarySearchBox")));

        window.FindFirstDescendant(cf => cf.ByAutomationId("HomeRailButton"))!.AsButton().Invoke();

        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeContinueReadingHeader")));
    }

    [Fact]
    public void AllFiveModules_RenderTheirEmptyStates_OnAFreshLibrary()
    {
        var window = _fixture.Window;

        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeContinueReadingHeader")));
        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeRecentlyAddedHeader")));
        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeBecauseYouReadEmptyState")));
        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeSpotlightHeader")));
        Assert.NotNull(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeReadingListSpotlightHeader")));

        Assert.Null(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeSpotlightCard")));
        Assert.Null(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeReadingListSpotlightCard")));
    }

    [Fact]
    public void RecentlyAddedCard_Click_NavigatesAwayFromHome()
    {
        Seed(context =>
        {
            var series = new Series { Name = "Freshly Added Series" };
            context.Series.Add(series);
            context.SaveChanges();
            context.Issues.Add(new Issue { SeriesId = series.Id, AddedTime = DateTime.UtcNow });
        });

        var window = _fixture.Window;
        window.FindFirstDescendant(cf => cf.ByAutomationId("HomeRailButton"))!.AsButton().Invoke();

        var card = window.FindFirstDescendant(cf => cf.ByAutomationId("HomeRecentlyAddedList"))!
            .FindFirstDescendant(cf => cf.ByAutomationId("PosterTileCard"))!;
        card.Click();

        Assert.Null(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeContinueReadingHeader")));
    }

    [Fact]
    public void SpotlightCard_Click_NavigatesAwayFromHome()
    {
        Seed(context =>
        {
            var series = new Series { Name = "Untouched Series" };
            context.Series.Add(series);
            context.SaveChanges();
            context.Issues.Add(new Issue { SeriesId = series.Id });
        });

        var window = _fixture.Window;
        window.FindFirstDescendant(cf => cf.ByAutomationId("HomeRailButton"))!.AsButton().Invoke();

        var card = window.FindFirstDescendant(cf => cf.ByAutomationId("HomeSpotlightCard"))!;
        card.AsButton().Invoke();

        Assert.Null(window.FindFirstDescendant(cf => cf.ByAutomationId("HomeContinueReadingHeader")));
    }
}
