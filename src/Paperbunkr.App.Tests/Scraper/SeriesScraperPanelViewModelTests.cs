using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.Scraper;

public sealed class SeriesScraperPanelViewModelTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);

    private static SeriesScrapeSummary Linked(string? name = "Batman", DateTime? lastScraped = null, int newOut = 1, params SeriesSourceLink[] more) =>
        new(new[] { new SeriesSourceLink(ComicProvider.Metron, "17270", name, name is null ? null : 2027) }.Concat(more).ToList(), 3, 2, lastScraped ?? Now.AddDays(-2), newOut);

    [Fact]
    public void A_linked_series_names_its_source_progress_and_new_releases()
    {
        var vm = new SeriesScraperPanelViewModel("Batman", () => Task.FromResult(""), () => Linked(), clock: () => Now);

        Assert.True(vm.IsLinked);
        Assert.Equal("Linked", vm.LinkBadgeText);
        Assert.Equal("Batman (2027) · Metron", vm.SourceText);
        Assert.Equal("2 of 3 issues matched · scraped 2 days ago", vm.DetailText);
        Assert.True(vm.HasNewIssues);
        Assert.Equal("1 new issue out since", vm.NewIssuesText);
        Assert.False(vm.HasOtherSources);
    }

    [Fact]
    public void Without_a_cached_source_name_it_falls_back_to_the_series_and_source_id()
    {
        var vm = new SeriesScraperPanelViewModel("Batman", () => Task.FromResult(""),
            () => Linked(name: null, lastScraped: Now.AddDays(-1), newOut: 0, new SeriesSourceLink(ComicProvider.ComicVine, "177871")), clock: () => Now);

        Assert.Equal("Batman · Metron #17270", vm.SourceText);
        Assert.Equal("2 of 3 issues matched · scraped yesterday", vm.DetailText);
        Assert.False(vm.HasNewIssues);
        Assert.True(vm.HasOtherSources);
        Assert.Equal("Also linked on ComicVine", vm.OtherSourcesText);
    }

    [Fact]
    public void An_unlinked_series_asks_to_be_scraped()
    {
        var vm = new SeriesScraperPanelViewModel("Spawn", () => Task.FromResult(""),
            () => new SeriesScrapeSummary(Array.Empty<SeriesSourceLink>(), 1, 0, null, 0), clock: () => Now);

        Assert.False(vm.IsLinked);
        Assert.Equal("Not matched yet", vm.LinkBadgeText);
        Assert.Equal("Scrape the series to find its match.", vm.SourceText);
        Assert.Equal("0 of 1 issue matched", vm.DetailText);
    }

    [Fact]
    public async Task Change_match_reports_its_result_and_reloads_the_summary()
    {
        int loads = 0;
        var vm = new SeriesScraperPanelViewModel("Batman", () => Task.FromResult(""),
            () => { loads++; return Linked(lastScraped: Now); },
            changeMatch: () => Task.FromResult("Linked to Metron: Batman (2027). Scrape series to fill in the comics."), clock: () => Now);

        Assert.True(vm.CanChangeMatch);
        Assert.Equal("2 of 3 issues matched · scraped today", vm.DetailText);
        await vm.ChangeMatchCommand.ExecuteAsync(null);

        Assert.Equal("Linked to Metron: Batman (2027). Scrape series to fill in the comics.", vm.StatusMessage);
        Assert.Equal(2, loads);
        Assert.False(vm.IsBusy);
    }
}
