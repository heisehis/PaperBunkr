using System.Threading;
using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Organizing;
using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Organizing;
using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Organizing;

namespace Paperbunkr.App.Tests;

public sealed class ScraperDialogViewModelTests
{
    [Fact]
    public void FileConflictDialog_replace_resolves_with_Replace_and_the_checkbox_state()
    {
        (CollisionResolution Resolution, bool ApplyToAllRemaining)? captured = null;
        var vm = new FileConflictDialogViewModel("Incoming", "Existing", "C:\\dest.cbz", result => captured = result);
        vm.ApplyToAllRemaining = true;

        vm.ReplaceCommand.Execute(null);

        Assert.Equal((CollisionResolution.Replace, true), captured);
    }

    [Fact]
    public void FileConflictDialog_rename_resolves_with_Rename()
    {
        (CollisionResolution Resolution, bool ApplyToAllRemaining)? captured = null;
        var vm = new FileConflictDialogViewModel("Incoming", "Existing", "C:\\dest.cbz", result => captured = result);

        vm.RenameCommand.Execute(null);

        Assert.Equal(CollisionResolution.Rename, captured!.Value.Resolution);
        Assert.False(captured.Value.ApplyToAllRemaining);
    }

    [Fact]
    public void FileConflictDialog_skip_resolves_with_Skip()
    {
        (CollisionResolution Resolution, bool ApplyToAllRemaining)? captured = null;
        var vm = new FileConflictDialogViewModel("Incoming", "Existing", "C:\\dest.cbz", result => captured = result);

        vm.SkipCommand.Execute(null);

        Assert.Equal(CollisionResolution.Skip, captured!.Value.Resolution);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(1, "1 issue")]
    [InlineData(2, "2 issues")]
    [InlineData(0, "0 issues")]
    public void ComicVineMatchCandidate_IssueCountLabel_singularizes_exactly_one(int? count, string expected)
    {
        var volume = new ComicVineVolumeSearchResult(1, "Batman", null, null, count, null);
        var candidate = new ComicVineMatchCandidateViewModel(ScoredFixtures.Scored(volume, 0), _ => { });

        Assert.Equal(expected, candidate.IssueCountLabel);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_orders_candidates_by_descending_score()
    {
        var low = new ComicVineVolumeSearchResult(1, "Low", null, null, null, null);
        var high = new ComicVineVolumeSearchResult(2, "High", null, null, null, null);
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1",
            "Batman",
            ScoredFixtures.Ranked((low, 10.0), (high, 90.0)),
            NoOpSearch,
            _ => { });

        Assert.Equal("High", vm.Candidates[0].Volume.Name);
        Assert.Equal("Low", vm.Candidates[1].Volume.Name);
    }

    private static readonly ScoreReason StartsAfter = new(ScoreReasonKind.SeriesStartsAfterBook, -500, "Starts 2027, after this book's 2024");

    [Fact]
    public void ComicVineMatchReviewDialog_puts_unlikely_runs_after_likely_ones_whatever_their_score()
    {
        var likely = new ComicVineVolumeSearchResult(1, "Avengers", "2023", "Marvel", 36, null);
        var unlikely = new ComicVineVolumeSearchResult(2, "Avengers", "2027", "Marvel", 3, null);
        var ranked = new RankedSearch(new[]
        {
            ScoredFixtures.Scored(unlikely, 200, StartsAfter),
            ScoredFixtures.Scored(likely, -26, new ScoreReason(ScoreReasonKind.SeriesHasNoYear, -100, "No start year listed")),
        }, "Avengers #30", 2024);

        var vm = new ComicVineMatchReviewDialogViewModel("Avengers #30", "Avengers", ranked, NoOpSearch, _ => { },
            settings: new ScrapeSettings { MatchGroupMode = MatchGroupMode.Likely });

        Assert.Equal(new[] { 1, 2 }, vm.Candidates.Select(c => c.Volume.Id));
        Assert.Same(vm.Candidates[0], vm.SelectedCandidate);
        Assert.False(vm.Candidates[0].IsUnlikely);
        Assert.Equal(string.Empty, vm.Candidates[0].GroupLabel);
        Assert.True(vm.Candidates[1].IsUnlikely);
        Assert.Equal("Unlikely for this book", vm.Candidates[1].GroupLabel);
        Assert.Equal(2, vm.CandidatesView.Groups!.Count);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_lists_each_reason_except_recency_with_signed_points()
    {
        var volume = new ComicVineVolumeSearchResult(2, "Avengers", "2027", "Marvel", 3, null);
        var scored = ScoredFixtures.Scored(volume, -595.01,
            new ScoreReason(ScoreReasonKind.Name, 5, "Name matches"),
            new ScoreReason(ScoreReasonKind.IssueBeyondCount, -100, "Only 3 issues, this is #30"),
            StartsAfter,
            new ScoreReason(ScoreReasonKind.CoverDateLead, 0, "a note"),
            new ScoreReason(ScoreReasonKind.Recency, -0.01, string.Empty));

        var candidate = new ComicVineMatchCandidateViewModel(scored, _ => { });

        Assert.Equal(new[] { "+5", "−100", "−500", "0" }, candidate.ScoreReasons.Select(r => r.PointsText));
        Assert.Equal(new[] { ScoreReasonTone.Gain, ScoreReasonTone.Penalty, ScoreReasonTone.Penalty, ScoreReasonTone.Neutral }, candidate.ScoreReasons.Select(r => r.Tone));
        Assert.StartsWith("Score -595: Name matches +5; Only 3 issues, this is #30 −100", candidate.ScoreHelpText);
    }

    [Fact]
    public async Task ComicVineMatchReviewDialog_shows_the_book_and_year_it_scored_against_and_updates_it_after_a_search()
    {
        var volume = new ComicVineVolumeSearchResult(1, "Avengers", "2027", "Marvel", 3, null);
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Avengers #1", "Avengers", RankedSearch.Empty("Avengers #1", 2026),
            (_, _, _) => Task.FromResult(new RankedSearch(new[] { ScoredFixtures.Scored(volume, 105) }, "Avengers #1", 2027)),
            _ => { });

        Assert.Equal("Scored as Avengers #1 · 2026", vm.ScoredAsText);

        await vm.SearchCommand.ExecuteAsync(null);

        Assert.Equal("Scored as Avengers #1 · 2027", vm.ScoredAsText);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_says_no_year_when_the_book_has_none()
    {
        var vm = new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", RankedSearch.Empty(), NoOpSearch, _ => { });

        Assert.Equal("Scored as Batman #1 · no year", vm.ScoredAsText);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_still_selects_the_top_row_when_every_run_is_unlikely()
    {
        var a = new ComicVineVolumeSearchResult(1, "Avengers", "2027", "Marvel", 3, null);
        var b = new ComicVineVolumeSearchResult(2, "Avengers", "2028", "Marvel", 1, null);
        var ranked = new RankedSearch(new[] { ScoredFixtures.Scored(b, -600, StartsAfter), ScoredFixtures.Scored(a, -395, StartsAfter) }, "Avengers #1", 2024);

        var vm = new ComicVineMatchReviewDialogViewModel("Avengers #1", "Avengers", ranked, NoOpSearch, _ => { });

        Assert.Equal(1, vm.SelectedCandidate!.Volume.Id);
        Assert.True(vm.ConfirmCommand.CanExecute(null));
    }

    [Fact]
    public void ComicVineMatchReviewDialog_top_candidate_is_pre_selected()
    {
        var low = new ComicVineVolumeSearchResult(1, "Low", null, null, null, null);
        var high = new ComicVineVolumeSearchResult(2, "High", null, null, null, null);
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1", "Batman", ScoredFixtures.Ranked((low, 10.0), (high, 90.0)), NoOpSearch, _ => { });

        Assert.Same(vm.Candidates[0], vm.SelectedCandidate);
        Assert.True(vm.Candidates[0].IsSelected);
        Assert.Equal("High", vm.Candidates[0].Volume.Name);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_selecting_a_candidate_does_not_resolve_the_dialog()
    {
        ComicVineVolumeSearchResult? resolved = null;
        var volume = new ComicVineVolumeSearchResult(1, "Batman", "1990", "DC Comics", 50, null);
        var vm = new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", ScoredFixtures.Ranked((volume, 100.0)), NoOpSearch, v => resolved = v);
        vm.Candidates[0].SelectCommand.Execute(null);

        Assert.Null(resolved);
        Assert.Same(vm.Candidates[0], vm.SelectedCandidate);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_confirm_resolves_with_the_selected_volume()
    {
        ComicVineVolumeSearchResult? resolved = null;
        var volume = new ComicVineVolumeSearchResult(1, "Batman", "1990", "DC Comics", 50, null);
        var vm = new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", ScoredFixtures.Ranked((volume, 100.0)), NoOpSearch, v => resolved = v);

        vm.ConfirmCommand.Execute(null);

        Assert.Same(volume, resolved);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_confirm_is_disabled_with_no_selection()
    {
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1", "Batman", RankedSearch.Empty(), NoOpSearch, _ => { });

        Assert.False(vm.ConfirmCommand.CanExecute(null));
    }

    [Fact]
    public void ComicVineMatchReviewDialog_skip_resolves_with_null()
    {
        ComicVineVolumeSearchResult? resolved = new(1, "Placeholder", null, null, null, null);
        var vm = new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", RankedSearch.Empty(), NoOpSearch, v => resolved = v);

        vm.SkipCommand.Execute(null);

        Assert.Null(resolved);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_skip_permanently_marks_the_book_and_resolves_with_null()
    {
        ComicVineVolumeSearchResult? resolved = new(1, "Placeholder", null, null, null, null);
        int markCalls = 0;
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1", "Batman", RankedSearch.Empty(), NoOpSearch, v => resolved = v,
            markPermanentlySkipped: () => markCalls++);

        vm.SkipPermanentlyCommand.Execute(null);

        Assert.Null(resolved);
        Assert.Equal(1, markCalls);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_plain_skip_never_calls_the_permanent_skip_marker()
    {
        int markCalls = 0;
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1", "Batman", RankedSearch.Empty(), NoOpSearch, _ => { },
            markPermanentlySkipped: () => markCalls++);

        vm.SkipCommand.Execute(null);

        Assert.Equal(0, markCalls);
    }

    [Fact]
    public void ComicVineMatchReviewDialog_SkipLabel_reflects_IsCtrlHeldOverSkip()
    {
        var vm = new ComicVineMatchReviewDialogViewModel("Batman #1", "Batman", RankedSearch.Empty(), NoOpSearch, _ => { });

        Assert.Equal("Skip this book", vm.SkipLabel);
        vm.IsCtrlHeldOverSkip = true;
        Assert.Equal("Skip this book (always)", vm.SkipLabel);
    }

    [Fact]
    public async Task ComicVineMatchReviewDialog_search_replaces_candidates_with_the_new_results()
    {
        var volume = new ComicVineVolumeSearchResult(1, "Batman Beyond", "1999", "DC Comics", 24, null);
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1",
            "Batman",
            RankedSearch.Empty(),
            (query, _, _) => Task.FromResult(ScoredFixtures.Ranked((volume, 50.0))),
            _ => { });

        await vm.SearchCommand.ExecuteAsync(null);

        var found = Assert.Single(vm.Candidates);
        Assert.Equal("Batman Beyond", found.Volume.Name);
        Assert.EndsWith("has no run called “Batman”. These are the closest names.", vm.SearchStatus);

        vm.SearchQuery = "Batman Beyond";
        await vm.SearchCommand.ExecuteAsync(null);
        Assert.Null(vm.SearchStatus);
    }

    [Fact]
    public async Task ComicVineMatchReviewDialog_search_with_no_results_sets_a_status_message()
    {
        var vm = new ComicVineMatchReviewDialogViewModel(
            "Batman #1",
            "Batmam",
            RankedSearch.Empty(),
            (query, _, _) => Task.FromResult(RankedSearch.Empty()),
            _ => { });

        await vm.SearchCommand.ExecuteAsync(null);

        Assert.Empty(vm.Candidates);
        Assert.EndsWith("has nothing called “Batmam”. Try fewer words, or another source.", vm.SearchStatus);
    }

    private static Task<RankedSearch> NoOpSearch(string query, CancellationToken cancellationToken, BookFacts? overrides = null) =>
        Task.FromResult(RankedSearch.Empty());

    [Fact]
    public void ComicVineIssueReviewDialog_pre_selects_the_auto_matched_issue()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        var issue2 = new ComicVineIssueSummary(2, "2", "Second", null);
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1, issue2 }, issue2, readOnlyPeek: false, _ => { });

        Assert.Same(vm.Candidates[1], vm.SelectedCandidate);
        Assert.True(vm.Candidates[1].IsSelected);
        Assert.False(vm.Candidates[0].IsSelected);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_sorts_candidates_naturally_not_by_the_apis_own_order()
    {
        var three = new ComicVineIssueSummary(3, "3", "Three", null);
        var one = new ComicVineIssueSummary(1, "1", "One", null);
        var two = new ComicVineIssueSummary(2, "2", "Two", null);
        var annual = new ComicVineIssueSummary(4, "Annual 1", "Annual", null);
        var vm = new ComicVineIssueReviewDialogViewModel("Batman", new[] { three, one, two, annual }, preSelected: null, readOnlyPeek: false, _ => { });

        Assert.Equal(new[] { "1", "2", "3", "Annual 1" }, vm.Candidates.Select(c => c.Issue.IssueNumber));
    }

    [Theory]
    [InlineData("2", "10", -1)]
    [InlineData("4", "4a", -1)]
    [InlineData("4a", "5", -1)]
    [InlineData("3", "Annual 1", -1)]
    [InlineData("TPB", "TPB 5", -1)]
    [InlineData("5", "5", 0)]
    public void NaturalKey_ordering_matches_CEs_real_natural_compare_for_realistic_issue_numbers(string a, string b, int expectedSign)
    {
        int cmp = ComicVineIssueReviewDialogViewModel.NaturalKeyComparer.Instance.Compare(
            ComicVineIssueReviewDialogViewModel.NaturalKey(a), ComicVineIssueReviewDialogViewModel.NaturalKey(b));

        Assert.Equal(expectedSign, Math.Sign(cmp));
    }

    [Theory]
    [InlineData("2", "10")]
    [InlineData("4", "4a")]
    [InlineData("4a", "5")]
    [InlineData("3", "Annual 1")]
    [InlineData("TPB", "TPB 5")]
    public void NaturalSortKey_orders_the_same_way_as_NaturalKeyComparer(string a, string b)
    {
        var issueA = new ComicVineIssueCandidateViewModel(new ComicVineIssueSummary(1, a, "A", null), _ => { });
        var issueB = new ComicVineIssueCandidateViewModel(new ComicVineIssueSummary(2, b, "B", null), _ => { });

        Assert.True(string.CompareOrdinal(issueA.NaturalSortKey, issueB.NaturalSortKey) < 0);
    }

    [Fact]
    public void NaturalSortKey_isEqual_ForEqualIssueNumbers()
    {
        var issueA = new ComicVineIssueCandidateViewModel(new ComicVineIssueSummary(1, "5", "A", null), _ => { });
        var issueB = new ComicVineIssueCandidateViewModel(new ComicVineIssueSummary(2, "5", "B", null), _ => { });

        Assert.Equal(issueA.NaturalSortKey, issueB.NaturalSortKey);
    }

    [Fact]
    public void NaturalKey_parses_a_unicode_fraction_between_its_neighboring_whole_numbers()
    {
        var five = ComicVineIssueReviewDialogViewModel.NaturalKey("5");
        var fiveQuarter = ComicVineIssueReviewDialogViewModel.NaturalKey("5¼");
        var fiveHalf = ComicVineIssueReviewDialogViewModel.NaturalKey("5½");
        var six = ComicVineIssueReviewDialogViewModel.NaturalKey("6");

        Assert.True(five.Number < fiveQuarter.Number);
        Assert.True(fiveQuarter.Number < fiveHalf.Number);
        Assert.True(fiveHalf.Number < six.Number);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_falls_back_to_the_first_issue_when_nothing_auto_matched()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1 }, preSelected: null, readOnlyPeek: false, _ => { });

        Assert.Same(vm.Candidates[0], vm.SelectedCandidate);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_confirm_resolves_with_the_selected_issue()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        ComicVineIssueReviewResult? resolved = null;
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1 }, issue1, readOnlyPeek: false, r => resolved = r);

        vm.ConfirmCommand.Execute(null);

        Assert.Equal(ComicVineIssueReviewOutcome.Confirmed, resolved!.Outcome);
        Assert.Same(issue1, resolved.Issue);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_skip_resolves_as_skipped()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        ComicVineIssueReviewResult? resolved = null;
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1 }, issue1, readOnlyPeek: false, r => resolved = r);

        vm.SkipCommand.Execute(null);

        Assert.Equal(ComicVineIssueReviewOutcome.Skipped, resolved!.Outcome);
        Assert.Null(resolved.Issue);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_skip_permanently_marks_the_book_and_resolves_as_skipped()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        ComicVineIssueReviewResult? resolved = null;
        int markCalls = 0;
        var vm = new ComicVineIssueReviewDialogViewModel(
            "Batman #2", new[] { issue1 }, issue1, readOnlyPeek: false, r => resolved = r,
            markPermanentlySkipped: () => markCalls++);

        vm.SkipPermanentlyCommand.Execute(null);

        Assert.Equal(ComicVineIssueReviewOutcome.Skipped, resolved!.Outcome);
        Assert.Equal(1, markCalls);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_SkipLabel_reflects_IsCtrlHeldOverSkip()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1 }, issue1, readOnlyPeek: false, _ => { });

        Assert.Equal("Skip", vm.SkipLabel);
        vm.IsCtrlHeldOverSkip = true;
        Assert.Equal("Skip (always)", vm.SkipLabel);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_go_back_resolves_as_went_back()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        ComicVineIssueReviewResult? resolved = null;
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1 }, issue1, readOnlyPeek: false, r => resolved = r);

        vm.GoBackCommand.Execute(null);

        Assert.Equal(ComicVineIssueReviewOutcome.WentBack, resolved!.Outcome);
    }

    [Fact]
    public void ComicVineIssueReviewDialog_peek_mode_close_does_not_affect_orchestrator_state()
    {
        var issue1 = new ComicVineIssueSummary(1, "1", "First", null);
        int resolveCount = 0;
        var vm = new ComicVineIssueReviewDialogViewModel("Batman #2", new[] { issue1 }, issue1, readOnlyPeek: true, _ => resolveCount++);

        Assert.True(vm.ReadOnlyPeek);
        vm.CloseCommand.Execute(null);

        Assert.Equal(1, resolveCount);
    }

    [Fact]
    public void ProfileSelectDialog_running_resolves_with_the_ticked_profiles()
    {
        var alpha = new OrganizerProfile { Id = 1, Name = "Alpha" };
        var beta = new OrganizerProfile { Id = 2, Name = "Beta" };
        IReadOnlyList<OrganizerProfile>? resolved = null;
        var vm = new ProfileSelectDialogViewModel(new[] { alpha, beta }, p => resolved = p);

        vm.Profiles[0].IsSelected = false;
        vm.Profiles[1].IsSelected = true;
        vm.RunCommand.Execute(null);

        Assert.Same(beta, Assert.Single(resolved!));
    }

    [Fact]
    public void ProfileSelectDialog_cancel_resolves_with_null()
    {
        IReadOnlyList<OrganizerProfile>? resolved = new List<OrganizerProfile> { new() { Id = 1, Name = "Placeholder" } };
        var vm = new ProfileSelectDialogViewModel(Array.Empty<OrganizerProfile>(), p => resolved = p);

        vm.CancelCommand.Execute(null);

        Assert.Null(resolved);
    }

    [Fact]
    public void ScrapeBatchSummaryDialog_SortsOutcomesIntoTheirOwnBuckets()
    {
        var outcomes = new[]
        {
            new ScrapeBookOutcome(1, "Batman #1", ScrapeOutcomeKind.Applied, "Matched \"Batman\""),
            new ScrapeBookOutcome(2, "Batman #2", ScrapeOutcomeKind.SkippedByUser, "Skipped"),
            new ScrapeBookOutcome(3, "Batman #3", ScrapeOutcomeKind.NoMatchFound, "No search results"),
            new ScrapeBookOutcome(4, "Batman #4", ScrapeOutcomeKind.Failed, "simulated failure"),
        };
        var vm = new ScrapeBatchSummaryDialogViewModel(new ScrapeBatchResult(outcomes), () => { });

        Assert.Equal(1, vm.Applied);
        Assert.Equal(1, vm.SkippedByUser);
        Assert.Equal(1, vm.NoMatchFound);
        Assert.Equal(1, vm.Failed);
        Assert.Equal(4, vm.Total);
        Assert.Equal(outcomes[0], Assert.Single(vm.AppliedOutcomes));
        Assert.Equal(outcomes[1], Assert.Single(vm.SkippedOutcomes));
        Assert.Equal(outcomes[2], Assert.Single(vm.NoMatchOutcomes));
        Assert.Equal(outcomes[3], Assert.Single(vm.FailedOutcomes));
        Assert.True(vm.HasApplied);
        Assert.True(vm.HasSkipped);
        Assert.True(vm.HasNoMatch);
        Assert.True(vm.HasFailed);
    }

    [Fact]
    public void ScrapeBatchSummaryDialog_EmptyBucketsReportAsNotHas()
    {
        var outcomes = new[] { new ScrapeBookOutcome(1, "Batman #1", ScrapeOutcomeKind.Applied, "Matched \"Batman\"") };
        var vm = new ScrapeBatchSummaryDialogViewModel(new ScrapeBatchResult(outcomes), () => { });

        Assert.True(vm.HasApplied);
        Assert.False(vm.HasSkipped);
        Assert.False(vm.HasNoMatch);
        Assert.False(vm.HasFailed);
        Assert.Empty(vm.SkippedOutcomes);
        Assert.Empty(vm.NoMatchOutcomes);
        Assert.Empty(vm.FailedOutcomes);
    }

    [Fact]
    public void ScrapeBatchSummaryDialog_ListsWhatNeedsYou_AndReturnsReviewUndoOrDone()
    {
        var outcomes = new[]
        {
            new ScrapeBookOutcome(1, "Batman #1", ScrapeOutcomeKind.Applied, "Matched \"Batman\""),
            new ScrapeBookOutcome(2, "Batman #2", ScrapeOutcomeKind.SkippedByUser, "Skipped"),
            new ScrapeBookOutcome(3, "X-Men #12", ScrapeOutcomeKind.NoMatchFound, "No search results"),
            new ScrapeBookOutcome(4, "Spawn #350", ScrapeOutcomeKind.Failed, "Timed out"),
        };
        var choices = new List<ScrapeSummaryChoice>();
        var vm = new ScrapeBatchSummaryDialogViewModel(new ScrapeBatchResult(outcomes), choices.Add, TimeSpan.FromSeconds(72), canUndo: true);

        Assert.Equal("4 comics · 1 min 12 s", vm.Subtitle);
        Assert.Equal(new[] { 4, 3 }, vm.NeedsYouRows.Select(r => r.Outcome.IssueId));
        Assert.Equal(new[] { "Try again", "Search again" }, vm.NeedsYouRows.Select(r => r.ActionLabel));
        Assert.Equal("Needs you · 2", vm.NeedsYouHeader);
        Assert.Equal("Review all 2", vm.ReviewAllLabel);
        Assert.False(vm.IsAppliedOpen);
        vm.ToggleAppliedCommand.Execute(null);
        Assert.True(vm.IsAppliedOpen);

        vm.ReviewOneCommand.Execute(vm.SkippedRows[0]);
        vm.ReviewAllCommand.Execute(null);
        vm.UndoRunCommand.Execute(null);
        vm.OkCommand.Execute(null);

        Assert.Equal(new[] { ScrapeSummaryChoiceKind.Review, ScrapeSummaryChoiceKind.Review, ScrapeSummaryChoiceKind.Undo, ScrapeSummaryChoiceKind.Done }, choices.Select(c => c.Kind));
        Assert.Equal(new[] { 2 }, choices[0].IssueIds);
        Assert.Equal(new[] { 4, 3 }, choices[1].IssueIds);
    }

    [Fact]
    public void ScrapeBatchSummaryDialog_OffersUndoOnlyWhenTheRunAppliedSomething()
    {
        var nothingApplied = new ScrapeBatchSummaryDialogViewModel(
            new ScrapeBatchResult(new[] { new ScrapeBookOutcome(1, "A", ScrapeOutcomeKind.NoMatchFound, null) }), _ => { }, canUndo: true);
        var applied = new ScrapeBatchSummaryDialogViewModel(
            new ScrapeBatchResult(new[] { new ScrapeBookOutcome(1, "A", ScrapeOutcomeKind.Applied, null) }), _ => { }, TimeSpan.FromSeconds(8), canUndo: true);

        Assert.False(nothingApplied.CanUndo);
        Assert.True(applied.CanUndo);
        Assert.Equal("1 comic · 8 s", applied.Subtitle);
    }

    [Fact]
    public void ScrapeBatchSummaryDialog_Ok_ResolvesTheDialog()
    {
        bool resolved = false;
        var vm = new ScrapeBatchSummaryDialogViewModel(new ScrapeBatchResult(Array.Empty<ScrapeBookOutcome>()), () => resolved = true);

        vm.OkCommand.Execute(null);

        Assert.True(resolved);
    }
}

public class ConflictHintTests
{
    [Fact]
    public void TheHint_NamesTheFileWithMorePagesAndTheLargerFile()
    {
        var incoming = new Paperbunkr.App.Scraper.ConflictFacts("a", 9_000_000, 30, null, ".cbz");
        var existing = new Paperbunkr.App.Scraper.ConflictFacts("b", 4_000_000, 24, null, ".cbr");

        Assert.Equal("The incoming file has more pages. The incoming file is larger.", Paperbunkr.App.Scraper.FileConflictDialogViewModel.BuildHint(incoming, existing));
        Assert.Equal("The file already there has more pages. The file already there is larger.", Paperbunkr.App.Scraper.FileConflictDialogViewModel.BuildHint(existing, incoming));
    }

    [Fact]
    public void TheHint_AdmitsWhenNothingSeparatesTheFiles()
    {
        var a = new Paperbunkr.App.Scraper.ConflictFacts("a", 5, null, null, null);

        Assert.Equal("Nothing here tells the two files apart.", Paperbunkr.App.Scraper.FileConflictDialogViewModel.BuildHint(a, a));
        Assert.Equal(string.Empty, Paperbunkr.App.Scraper.FileConflictDialogViewModel.BuildHint(null, a));
    }

    [Theory]
    [InlineData(512L, "512 B")]
    [InlineData(2048L, "2 KB")]
    [InlineData(5_242_880L, "5.0 MB")]
    public void SizeText_IsHumanReadable(long bytes, string expected) =>
        Assert.Equal(expected, Paperbunkr.App.Scraper.ConflictFacts.FormatSize(bytes));
}

public class OrganizeResultTests
{
    [Fact]
    public void TheUndoLine_SaysHowManyCameBack()
    {
        Assert.Equal("Put 3 comics back.", Paperbunkr.App.Scraper.OrganizeResultDialogViewModel.DescribeUndo(new Paperbunkr.Data.Organizing.UndoResult(3, 0, System.Array.Empty<string>())));
        Assert.Equal("Put 1 comic back; 2 could not be moved.", Paperbunkr.App.Scraper.OrganizeResultDialogViewModel.DescribeUndo(new Paperbunkr.Data.Organizing.UndoResult(1, 2, System.Array.Empty<string>())));
    }

    [Fact]
    public async System.Threading.Tasks.Task UndoRun_RunsOnce_AndShowsTheOutcome()
    {
        int calls = 0;
        var vm = new Paperbunkr.App.Scraper.OrganizeResultDialogViewModel(
            System.Array.Empty<Paperbunkr.Data.Organizing.ProfileResult>(),
            () => { calls++; return System.Threading.Tasks.Task.FromResult(new Paperbunkr.Data.Organizing.UndoResult(2, 0, System.Array.Empty<string>())); },
            () => { });

        await vm.UndoRunCommand.ExecuteAsync(null);
        await vm.UndoRunCommand.ExecuteAsync(null);

        Assert.Equal(1, calls);
        Assert.Equal("Put 2 comics back.", vm.UndoStatus);
        Assert.True(vm.Undone);
    }
}

public class GoalSummaryTests
{
    [Fact]
    public void TheSummary_ReadsLikeTheGoal()
    {
        using var _ = new System.IO.MemoryStream();
        var b = typeof(Paperbunkr.App.ViewModels.GoalEditorViewModel).GetMethod("BuildSummary")!;
        string Call(Paperbunkr.Data.Entities.GoalKind k, Paperbunkr.Data.Entities.GoalMetric m, string t, Paperbunkr.Data.Entities.GoalPeriodKind p, bool whole, int scopes) =>
            (string)b.Invoke(null, new object[] { k, m, t, p, whole, scopes })!;

        Assert.Equal("Read 50 issues this year, anywhere in your library.", Call(Paperbunkr.Data.Entities.GoalKind.Count, Paperbunkr.Data.Entities.GoalMetric.Items, "50", Paperbunkr.Data.Entities.GoalPeriodKind.ThisYear, true, 0));
        Assert.Equal("Read a number of pages this month, within 2 chosen scopes.", Call(Paperbunkr.Data.Entities.GoalKind.Count, Paperbunkr.Data.Entities.GoalMetric.Pages, "", Paperbunkr.Data.Entities.GoalPeriodKind.ThisMonth, false, 2));
        Assert.Equal("Finish everything within 1 chosen scope.", Call(Paperbunkr.Data.Entities.GoalKind.Finish, Paperbunkr.Data.Entities.GoalMetric.Items, "", Paperbunkr.Data.Entities.GoalPeriodKind.NoDeadline, false, 1));
    }
}

public class PreviewGroupTests
{
    [Fact]
    public void Rows_GroupUnderTheirDestinationFolder()
    {
        var rows = new[]
        {
            new Paperbunkr.Data.Organizing.PlanPreviewRow("A #1", "C:\\in\\a.cbz", "C:\\lib\\Marvel\\A\\A #1.cbz"),
            new Paperbunkr.Data.Organizing.PlanPreviewRow("A #2", "C:\\in\\b.cbz", "C:\\lib\\Marvel\\A\\A #2.cbz"),
            new Paperbunkr.Data.Organizing.PlanPreviewRow("B #1", "C:\\in\\c.cbz", "C:/lib/DC/B/B #1.cbz"),
        };

        var groups = Paperbunkr.App.Scraper.OrganizePreviewDialogViewModel.GroupByFolder(rows);

        Assert.Equal(2, groups.Count);
        Assert.Equal("C:\\lib\\Marvel\\A", groups[0].Folder);
        Assert.Equal("2 comics", groups[0].CountText);
        Assert.Equal("C:\\lib\\DC\\B", groups[1].Folder);
        Assert.Equal("1 comic", groups[1].CountText);
    }
}
