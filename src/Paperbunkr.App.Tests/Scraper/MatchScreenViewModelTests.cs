using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Tests.Scraper;

public sealed class MatchScreenViewModelTests
{
    private static ComicVineVolumeSearchResult Run(int id, string name, int year, int count, string publisher = "DC Comics") =>
        new(id, name, year.ToString(System.Globalization.CultureInfo.InvariantCulture), publisher, count, null);

    private static RankedSearch Batman(string? number = "1", int? year = 2027) => new(new[]
    {
        ScoredFixtures.Scored(Run(1, "Batman", 2016, 150), 105),
        ScoredFixtures.Scored(Run(2, "Batman", 2027, 3), 105.01),
        ScoredFixtures.Scored(Run(3, "Absolute Batman", 2024, 20), 104),
        ScoredFixtures.Scored(Run(4, "Batman 2026 Annual", 2027, 1), 90),
        ScoredFixtures.Scored(Run(5, "Batman", 2016, 60, "Panini Comics"), 99),
        ScoredFixtures.Scored(Run(6, "Batman: Hush TPB", 2003, 1), 95),
    }, $"Batman #{number}", year, number);

    private static Task<RankedSearch> NoOpSearch(string query, CancellationToken cancellationToken, BookFacts? overrides = null) =>
        Task.FromResult(RankedSearch.Empty());

    private static ComicVineMatchReviewDialogViewModel Dialog(RankedSearch ranked, ScrapeSettings? settings = null,
        Func<int, Task<IReadOnlyList<ComicVineIssueSummary>>>? loadIssues = null, Action<MatchChoice?>? resolveChoice = null,
        ScrapeOrchestrator.SearchAndRankDelegate? search = null, Func<ComicVineIssueSummary?, string?, CancellationToken, Task<double?>>? coverSimilarity = null,
        bool requireIssue = false, Action<ScrapeSettings>? saveSettings = null) =>
        new("Batman #1", "Batman", ranked, search ?? NoOpSearch, _ => { }, loadIssues: loadIssues, resolveChoice: resolveChoice,
            settings: settings ?? new ScrapeSettings(), saveSettings: saveSettings, coverSimilarity: coverSimilarity, requireIssue: requireIssue)
        {
            IssueLoadSettle = TimeSpan.Zero,
        };

    [Fact]
    public void Kind_grouping_orders_same_name_first_then_similar_annual_collected_and_reprints()
    {
        var vm = Dialog(Batman());

        Assert.Equal(new[] { 2, 1, 3, 4, 6, 5 }, vm.Candidates.Select(c => c.Volume.Id));
        Assert.Equal(new[] { "Same name", "Same name", "Similar names", "Annuals & specials", "Collected editions", "Other-language reprints" },
            vm.Candidates.Select(c => c.GroupLabel));
        Assert.Equal(5, vm.CandidatesView.Groups!.Count);
        Assert.Equal(2, vm.SelectedCandidate!.Volume.Id);
    }

    [Fact]
    public void Switching_to_no_grouping_sorts_by_score_and_is_remembered()
    {
        ScrapeSettings? saved = null;
        var settings = new ScrapeSettings();
        var vm = Dialog(Batman(), settings, saveSettings: s => saved = s);

        vm.SetGroupModeCommand.Execute("None");

        Assert.Equal(new[] { 2, 1, 3, 5, 6, 4 }, vm.Candidates.Select(c => c.Volume.Id));
        Assert.All(vm.Candidates, c => Assert.Equal(string.Empty, c.GroupLabel));
        Assert.Same(settings, saved);
        Assert.Equal(MatchGroupMode.None, settings.MatchGroupMode);
    }

    [Fact]
    public void Facets_count_the_results_and_filters_narrow_the_list_until_cleared()
    {
        var vm = Dialog(Batman());

        var publisher = vm.FacetGroups.Single(g => g.Title == "Publisher");
        Assert.Equal(5, publisher.Facets.Single(f => f.Value == "DC Comics").Count);
        Assert.Equal(1, publisher.Facets.Single(f => f.Value == "Panini Comics").Count);

        publisher.Facets.Single(f => f.Value == "DC Comics").ToggleCommand.Execute(null);
        vm.FacetGroups.Single(g => g.Title == "Format").Facets.Single(f => f.Value == "Issues").ToggleCommand.Execute(null);

        Assert.Equal(new[] { 2, 1, 3 }, vm.VisibleCandidates().Select(c => c.Volume.Id));
        Assert.Equal("Filters · 2", vm.FiltersButtonText);
        Assert.Equal("6 runs · 3 shown", vm.CountsText);

        vm.ClearFiltersCommand.Execute(null);

        Assert.Equal(6, vm.VisibleCandidates().Count);
        Assert.False(vm.HasActiveFilters);
    }

    [Fact]
    public void A_filter_that_hides_the_selected_run_moves_the_selection_to_the_first_visible_one()
    {
        var vm = Dialog(Batman());

        vm.FacetGroups.Single(g => g.Title == "Publisher").Facets.Single(f => f.Value == "Panini Comics").ToggleCommand.Execute(null);

        Assert.Equal(5, vm.SelectedCandidate!.Volume.Id);
    }

    [Fact]
    public async Task Selecting_a_run_loads_its_issues_and_preselects_the_books_number()
    {
        var issues = new[] { new ComicVineIssueSummary(10, "1", "Men of Vision", null), new ComicVineIssueSummary(11, "2", "Part 2", null) };
        var loaded = new List<int>();
        var vm = Dialog(Batman(), loadIssues: id =>
        {
            loaded.Add(id);
            return Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(issues);
        });

        await Task.Yield();

        Assert.Equal(new[] { 2 }, loaded);
        Assert.Equal(2, vm.SelectedRunIssues.Count);
        Assert.Equal(10, vm.SelectedIssue!.Summary.Id);
        Assert.True(vm.SelectedIssue.IsBookIssue);
        Assert.Equal("Your #1 found", vm.IssuesStatus);
        Assert.Equal("Use Batman (2027) #1", vm.ConfirmText);
    }

    [Fact]
    public async Task Confirming_returns_the_run_the_issue_and_any_corrected_facts()
    {
        MatchChoice? choice = null;
        BookFacts? searchedWith = null;
        var issues = new[] { new ComicVineIssueSummary(10, "1", "Men of Vision", null) };
        var vm = Dialog(Batman("2025", 2026),
            loadIssues: _ => Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(issues),
            resolveChoice: c => choice = c,
            search: (_, _, overrides) =>
            {
                searchedWith = overrides;
                return Task.FromResult(Batman(overrides?.Number, overrides?.Year));
            });
        await Task.Yield();

        vm.EditFactsCommand.Execute(null);
        Assert.Equal("2025", vm.EditNumber);
        vm.EditNumber = "1";
        vm.EditYear = "2027";
        await vm.ApplyFactsCommand.ExecuteAsync(null);
        await Task.Yield();

        Assert.Equal(new BookFacts("1", 2027), searchedWith);
        Assert.Equal("Scored as Batman #1 · 2027", vm.ScoredAsText);

        vm.ConfirmCommand.Execute(null);

        Assert.NotNull(choice);
        Assert.Equal(2, choice!.Volume.Id);
        Assert.Equal(10, choice.Issue!.Id);
        Assert.Equal(new BookFacts("1", 2027), choice.CorrectedFacts);
    }

    [Fact]
    public async Task When_an_issue_is_required_confirm_waits_for_one_unless_the_run_lists_none()
    {
        var withIssues = Dialog(Batman("30"), requireIssue: true,
            loadIssues: _ => Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(new[] { new ComicVineIssueSummary(10, "1", "One", null) }));
        await Task.Yield();

        Assert.Null(withIssues.SelectedIssue);
        Assert.Equal("No #30 in this run - pick one", withIssues.IssuesStatus);
        Assert.False(withIssues.ConfirmCommand.CanExecute(null));
        withIssues.SelectedIssue = withIssues.SelectedRunIssues[0];
        Assert.True(withIssues.ConfirmCommand.CanExecute(null));

        var noIssues = Dialog(Batman(), requireIssue: true, loadIssues: _ => Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(Array.Empty<ComicVineIssueSummary>()));
        await Task.Yield();
        Assert.True(noIssues.ConfirmCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cover_matches_are_worked_out_for_the_selected_run_only()
    {
        var asked = new List<string?>();
        var vm = Dialog(Batman(), coverSimilarity: (issue, fallback, _) =>
        {
            asked.Add(fallback);
            return Task.FromResult<double?>(0.94);
        });
        await Task.Yield();

        Assert.Single(asked);
        Assert.Equal("94%", vm.SelectedCandidate!.CoverMatchText);
        Assert.True(vm.SelectedCandidate.IsStrongCoverMatch);
        Assert.Equal("—", vm.Candidates.Single(c => c.Volume.Id == 1).CoverMatchText);

        vm.MoveSelection(1);
        await Task.Yield();

        Assert.Equal(2, asked.Count);
        Assert.Equal("94%", vm.Candidates.Single(c => c.Volume.Id == 1).CoverMatchText);
    }

    [Fact]
    public async Task Moving_through_runs_quickly_only_loads_the_run_the_selection_settles_on()
    {
        var loaded = new List<int>();
        var vm = Dialog(Batman(), loadIssues: id =>
        {
            loaded.Add(id);
            return Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(new[] { new ComicVineIssueSummary(id * 10, "1", "One", null) });
        });
        await Task.Yield();
        vm.IssueLoadSettle = TimeSpan.FromMilliseconds(150);

        vm.MoveSelection(1);
        vm.MoveSelection(1);
        vm.MoveSelection(1);
        Assert.Equal("Loading issues…", vm.IssuesStatus);
        await Task.Delay(600);

        Assert.Equal(new[] { 2, 4 }, loaded);
        Assert.Equal(40, vm.SelectedIssue!.Summary.Id);
    }

    [Fact]
    public async Task Closing_the_screen_cancels_the_issue_load_still_running()
    {
        CancellationToken seen = default;
        var gate = new TaskCompletionSource<IReadOnlyList<ComicVineIssueSummary>>();
        var vm = new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", Batman(), NoOpSearch, _ => { },
            resolveChoice: _ => { }, settings: new ScrapeSettings(),
            loadIssuesWithCancel: (_, ct) =>
            {
                seen = ct;
                return gate.Task;
            });

        Assert.True(vm.IsLoadingIssues);
        vm.SkipCommand.Execute(null);

        Assert.True(seen.IsCancellationRequested);
        gate.SetResult(new[] { new ComicVineIssueSummary(10, "1", "One", null) });
        await Task.Yield();
        Assert.Empty(vm.SelectedRunIssues);
    }

    [Fact]
    public void Hidden_columns_are_saved_and_series_is_always_shown()
    {
        ScrapeSettings? saved = null;
        var settings = new ScrapeSettings();
        var vm = Dialog(Batman(), settings, saveSettings: s => saved = s);

        Assert.True(vm.IsColumnVisible("Series"));
        Assert.True(vm.IsColumnVisible("Cover"));
        Assert.False(vm.IsColumnVisible("Status"));

        vm.Columns.Single(c => c.Key == "Status").IsVisible = true;
        vm.Columns.Single(c => c.Key == "Publisher").IsVisible = false;

        Assert.Same(settings, saved);
        Assert.Contains("Status", settings.MatchColumns);
        Assert.DoesNotContain("Publisher", settings.MatchColumns);
        Assert.DoesNotContain(vm.Columns, c => c.Key == "Series");
    }

    [Fact]
    public void Keyboard_moves_follow_the_visible_order_and_only_one_row_is_expanded()
    {
        var vm = Dialog(Batman());

        vm.MoveSelection(1);
        Assert.Equal(1, vm.SelectedCandidate!.Volume.Id);
        vm.MoveSelection(-5);
        Assert.Equal(2, vm.SelectedCandidate!.Volume.Id);

        vm.ExpandSelected();
        Assert.True(vm.Candidates[0].IsExpanded);
        vm.ToggleExpandCommand.Execute(vm.Candidates[1]);
        Assert.False(vm.Candidates[0].IsExpanded);
        Assert.True(vm.Candidates[1].IsExpanded);
        vm.CollapseExpanded();
        Assert.All(vm.Candidates, c => Assert.False(c.IsExpanded));
    }

    [Fact]
    public void Rows_say_how_long_a_run_lasted()
    {
        var ended = new ComicVineVolumeSearchResult(1, "Batman", "2016", "DC Comics", 150, null, EndYear: 2021);
        var running = new ComicVineVolumeSearchResult(2, "Batman", "2027", "DC Comics", 3, null);
        var oneShot = new ComicVineVolumeSearchResult(3, "Batman 2026 Annual", "2027", "DC Comics", 1, null);

        Assert.Equal("2016–2021", new ComicVineMatchCandidateViewModel(ScoredFixtures.Scored(ended, 1), _ => { }).YearsText);
        Assert.Equal("2027–", new ComicVineMatchCandidateViewModel(ScoredFixtures.Scored(running, 1), _ => { }).YearsText);
        Assert.Equal("2027", new ComicVineMatchCandidateViewModel(ScoredFixtures.Scored(oneShot, 1), _ => { }).YearsText);
    }
}
