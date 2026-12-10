using Paperbunkr.App.Scraper;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Organizing;

namespace Paperbunkr.App.Tests;

public sealed class ScraperScrapeBatchHeaderViewModelTests
{
    [Fact]
    public void ProgressLabel_reflects_current_index_and_total()
    {
        var vm = new ScrapeBatchHeaderViewModel(5, () => { });

        vm.ReportProgress(ScrapePhase.Single, 5, 3, "Batman #3", null);

        Assert.Equal("Book 3 of 5", vm.ProgressLabel);
        Assert.Equal("Batman #3", vm.CurrentBookLabel);
    }

    [Fact]
    public void ProgressLabel_reflects_the_two_auto_choose_phases_separately()
    {
        var vm = new ScrapeBatchHeaderViewModel(10, () => { });

        vm.ReportProgress(ScrapePhase.AutoMatching, 10, 4, "Batman #4", null);
        Assert.Equal("Auto-matching 4 of 10", vm.ProgressLabel);

        vm.ReportProgress(ScrapePhase.Reviewing, 3, 1, "Batman #7", null);
        Assert.Equal("Reviewing 1 of 3", vm.ProgressLabel);
    }

    [Fact]
    public void ReportProgress_with_null_cover_bytes_leaves_CurrentCover_null()
    {
        var vm = new ScrapeBatchHeaderViewModel(1, () => { });

        vm.ReportProgress(ScrapePhase.Single, 1, 1, "Batman #1", null);

        Assert.Null(vm.CurrentCover);
    }

    [Fact]
    public void ReportProgress_with_malformed_cover_bytes_leaves_CurrentCover_null_rather_than_throwing()
    {
        var vm = new ScrapeBatchHeaderViewModel(1, () => { });

        vm.ReportProgress(ScrapePhase.Single, 1, 1, "Batman #1", new byte[] { 1, 2, 3 });

        Assert.Null(vm.CurrentCover);
    }

    [Fact]
    public void Pause_and_resume_call_through_and_show_in_the_label()
    {
        int paused = 0, resumed = 0;
        var vm = new ScrapeBatchHeaderViewModel(6, () => { }, () => paused++, () => resumed++);
        vm.ReportProgress(ScrapePhase.Single, 6, 3, "Batman #3", null);

        vm.TogglePauseCommand.Execute(null);
        Assert.True(vm.IsPaused);
        Assert.Equal("Resume", vm.PauseLabel);
        Assert.Equal("Paused · Book 3 of 6", vm.ProgressLabel);

        vm.TogglePauseCommand.Execute(null);
        Assert.False(vm.IsPaused);
        Assert.Equal((1, 1), (paused, resumed));
        Assert.True(vm.CanPause);
        Assert.False(new ScrapeBatchHeaderViewModel(1, () => { }).CanPause);
    }

    [Fact]
    public void Outcomes_and_deferrals_keep_the_counts_current()
    {
        var vm = new ScrapeBatchHeaderViewModel(6, () => { });

        vm.RecordOutcome(new ScrapeBookOutcome(1, "A", ScrapeOutcomeKind.Applied, null));
        vm.RecordOutcome(new ScrapeBookOutcome(2, "B", ScrapeOutcomeKind.NoMatchFound, null));
        vm.RecordOutcome(new ScrapeBookOutcome(3, "C", ScrapeOutcomeKind.Failed, null));
        vm.RecordDeferred();
        vm.RecordDeferred();

        Assert.Equal("1 applied", vm.AppliedText);
        Assert.Equal("2 no match", vm.NoMatchText);
        Assert.Equal("2 need you", vm.NeedsYouText);

        vm.ReportProgress(ScrapePhase.Reviewing, 2, 1, "D", null);
        vm.RecordOutcome(new ScrapeBookOutcome(4, "D", ScrapeOutcomeKind.Applied, null));

        Assert.Equal("1 need you", vm.NeedsYouText);
        Assert.Equal("2 applied", vm.AppliedText);
    }

    [Fact]
    public void Time_left_appears_after_three_books_and_leaves_paused_time_out()
    {
        var now = new DateTime(2026, 12, 3, 20, 0, 0, DateTimeKind.Utc);
        var vm = new ScrapeBatchHeaderViewModel(10, () => { }, () => { }, () => { }, () => now);

        now = now.AddSeconds(60);
        vm.ReportProgress(ScrapePhase.Single, 10, 3, "C", null);
        Assert.Null(vm.TimeLeftText);

        vm.TogglePauseCommand.Execute(null);
        now = now.AddMinutes(30);
        vm.TogglePauseCommand.Execute(null);
        now = now.AddSeconds(30);
        vm.ReportProgress(ScrapePhase.Single, 10, 4, "D", null);

        Assert.Equal("about 4 min left", vm.TimeLeftText);

        vm.ReportProgress(ScrapePhase.Reviewing, 2, 1, "E", null);
        Assert.Null(vm.TimeLeftText);
    }

    [Fact]
    public void Cancel_invokes_the_supplied_callback_exactly_once()
    {
        int calls = 0;
        var vm = new ScrapeBatchHeaderViewModel(1, () => calls++);

        vm.CancelCommand.Execute(null);

        Assert.Equal(1, calls);
    }
}
