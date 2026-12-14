using Paperbunkr.App.Scraper;

namespace Paperbunkr.App.Tests.Scraper;

public sealed class ScrapeTimingTests
{
    [Fact]
    public async Task Time_on_the_match_screen_is_counted_as_waiting_on_you_not_as_work()
    {
        var now = TimeSpan.Zero;
        var timing = new ScrapeTiming(() => now);

        timing.BookStarted("Batman #1");
        now += TimeSpan.FromSeconds(2);
        await timing.WithUserAsync(() =>
        {
            now += TimeSpan.FromSeconds(30);
            return Task.FromResult(0);
        });
        now += TimeSpan.FromSeconds(1);

        timing.BookStarted("Batman #2");
        now += TimeSpan.FromSeconds(5);

        Assert.Equal("Scrape timing: 2 book steps in 38.0 s - 8.0 s working, 30.0 s waiting on you; slowest \"Batman #2\" 5.0 s working", timing.Summary());
    }
}
