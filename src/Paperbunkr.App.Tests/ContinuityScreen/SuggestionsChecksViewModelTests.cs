using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Tests.ContinuityScreen;

[Collection(nameof(AvaloniaTestCollection))]
public class SuggestionsChecksViewModelTests : ContinuityScreenTestBase
{
    private static void SeedArcIssues(string arcName, string publisher, params (string SeriesName, string Number)[] issues)
    {
        using var context = PaperbunkrDb.CreateContext();
        foreach (var (seriesName, number) in issues)
        {
            var series = new Series { Name = seriesName };
            context.Series.Add(series);
            context.SaveChanges();
            context.Issues.Add(new Issue { SeriesId = series.Id, Number = number, StoryArc = arcName, Publisher = publisher });
        }

        context.SaveChanges();
    }

    private static (int ProviderEvent, int UserEvent) SeedPossibleDuplicate()
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = "Hulk" };
        series.Issues.Add(new Issue { Number = "92" });
        series.Issues.Add(new Issue { Number = "93" });
        context.Series.Add(series);
        context.SaveChanges();

        StoryEvent Make(string name, StoryEventOrigin origin)
        {
            var e = new StoryEvent { Name = name, Origin = origin, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            int position = 1;
            foreach (var issue in series.Issues)
            {
                e.Members.Add(new EventMembership { IssueId = issue.Id, Position = position++ });
            }

            context.StoryEvents.Add(e);
            return e;
        }

        var provider = Make("Hulk: Planet Hulk", StoryEventOrigin.Provider);
        var mine = Make("Planet Hulk", StoryEventOrigin.User);
        context.SaveChanges();
        return (provider.Id, mine.Id);
    }

    private static ContinuityUniverseLinkSuggestion SeedProviderUniverseLinkSuggestion(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var issues = context.Issues.Where(issue => issue.SeriesId == seriesId).OrderBy(issue => issue.Id).ToList();
        foreach (var issue in issues)
        {
            context.IssueUniverseEvidence.AddRange(
                new IssueUniverseEvidence { IssueId = issue.Id, Provider = ComicProvider.Metron, ExternalUniverseId = "21", Name = "Earth-616" },
                new IssueUniverseEvidence { IssueId = issue.Id, Provider = ComicProvider.VerseDB, ExternalUniverseId = "33", Name = "Marvel Universe" });
        }

        var firstIssue = issues[0];
        context.ComicMetadataExternalIds.AddRange(
            new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = firstIssue.Id, Provider = ComicProvider.Metron, ExternalId = "101" },
            new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = firstIssue.Id, Provider = ComicProvider.VerseDB, ExternalId = "201" });
        context.IssueProviderStoryArcEvidence.Add(new IssueProviderStoryArcEvidence
        {
            IssueId = firstIssue.Id, Provider = ComicProvider.VerseDB, ExternalStoryArcId = "301", Name = "Secret Wars",
        });
        context.SaveChanges();
        return Assert.Single(ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context));
    }

    [Fact]
    public void StoryEventCandidates_ComeFromLocalGrouping_AndCountOnTheSidebarBadge()
    {
        SeedArcIssues("Civil War", "Marvel", ("Avengers", "1"), ("Iron Man", "1"));
        var vm = CreateScreen();

        vm.RefreshStoryEventCandidates();

        var candidate = Assert.Single(vm.Suggestions.NewStoryEventCandidates);
        Assert.Equal("Civil War", candidate.ArcName);
        Assert.Equal(2, candidate.MemberCount);
        Assert.Equal(1, vm.Sidebar.SuggestionsCount);
        Assert.True(vm.Sidebar.HasSuggestions);
    }

    [Fact]
    public async Task AcceptingACandidate_CreatesTheEvent_RemovesTheRowAfterTheTick_AndOpensIt()
    {
        SeedArcIssues("Civil War", "Marvel", ("Avengers", "1"), ("Iron Man", "1"));
        var vm = CreateScreen();
        vm.RefreshStoryEventCandidates();

        await vm.Suggestions.NewStoryEventCandidates.Single().AcceptCommand.ExecuteAsync(null);
        Drain();

        Assert.Empty(vm.Suggestions.NewStoryEventCandidates);
        using var context = PaperbunkrDb.CreateContext();
        var storyEvent = Assert.Single(context.StoryEvents);
        Assert.Equal("Civil War", storyEvent.Name);
        Assert.Equal(2, context.EventMemberships.Count(m => m.StoryEventId == storyEvent.Id));
        Assert.Equal(storyEvent.Id, vm.ActiveEventId);
    }

    [Fact]
    public void DismissingACandidate_IsDeferred_AndRemembered()
    {
        SeedArcIssues("Civil War", "Marvel", ("Avengers", "1"), ("Iron Man", "1"));
        var vm = CreateScreen();
        vm.RefreshStoryEventCandidates();

        vm.Suggestions.NewStoryEventCandidates.Single().DismissCommand.Execute(null);
        Assert.Single(vm.Suggestions.NewStoryEventCandidates);
        Drain();
        Assert.Empty(vm.Suggestions.NewStoryEventCandidates);
        Assert.Equal(0, vm.Sidebar.SuggestionsCount);

        vm.RefreshStoryEventCandidates();
        Assert.Empty(vm.Suggestions.NewStoryEventCandidates);
        using var context = PaperbunkrDb.CreateContext();
        Assert.Empty(context.StoryEvents);
    }

    [Fact]
    public void PossibleDuplicates_ShowOnlyWhenThereArePairs()
    {
        var vm = CreateScreen();
        vm.RefreshPossibleDuplicates();
        Assert.False(vm.Suggestions.HasPossibleDuplicates);
        Assert.True(vm.Suggestions.IsEmpty);

        SeedPossibleDuplicate();
        vm.RefreshPossibleDuplicates();

        var row = Assert.Single(vm.Suggestions.PossibleDuplicates);
        Assert.True(row.IsPair);
        Assert.Equal("Names match, 2 of 2 issues shared", row.Reason);
        Assert.Equal("Keeps “Planet Hulk”", row.KeptLabel);
    }

    [Fact]
    public void Merge_ActsOnlyAfterTheDispatcherRuns_AndSwitchesAwayFromTheMergedEvent()
    {
        var (provider, mine) = SeedPossibleDuplicate();
        var vm = CreateScreen();
        vm.LoadEvent(provider);
        vm.RefreshPossibleDuplicates();

        vm.Suggestions.PossibleDuplicates.Single().MergeCommand.Execute(null);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(2, context.StoryEvents.Count());
        }

        Drain();

        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal(mine, context.StoryEvents.Single().Id);
        }

        Assert.Equal(mine, vm.ActiveEventId);
        Assert.Empty(vm.Suggestions.PossibleDuplicates);
    }

    [Fact]
    public void NotTheSame_IsDeferred_AndRemembered()
    {
        SeedPossibleDuplicate();
        var vm = CreateScreen();
        vm.RefreshPossibleDuplicates();

        vm.Suggestions.PossibleDuplicates.Single().NotTheSameCommand.Execute(null);
        Assert.Single(vm.Suggestions.PossibleDuplicates);
        Drain();

        Assert.Empty(vm.Suggestions.PossibleDuplicates);
        vm.RefreshPossibleDuplicates();
        Assert.Empty(vm.Suggestions.PossibleDuplicates);
    }

    [Fact]
    public async Task CheckStoryEvents_ReportsOneActivitySummary_CoveringBothSteps()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var series = new Series { Name = "Hulk" };
            series.Issues.Add(new Issue { Number = "92" });
            context.Series.Add(series);
            context.SaveChanges();
            foreach (var name in new[] { "Planet Hulk", "Hulk: Planet Hulk" })
            {
                var e = new StoryEvent { Name = name, Origin = StoryEventOrigin.Provider, ComicVineArcId = "4512", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
                e.Members.Add(new EventMembership { IssueId = series.Issues[0].Id, Position = 1 });
                context.StoryEvents.Add(e);
            }

            context.SaveChanges();
        }

        var activity = QuietActivity();
        var vm = CreateScreen(activity: activity);

        await vm.Suggestions.CheckStoryEventsCommand.ExecuteAsync(null);

        var job = Assert.Single(activity.RecentJobs);
        Assert.Contains("1 duplicate merged", job.ResultSummary);
        Assert.Contains("connection", job.ResultSummary);
        Assert.Equal(job.ResultSummary, vm.Suggestions.StoryEventCheckResult);
        using var check = PaperbunkrDb.CreateContext();
        Assert.Equal(1, check.StoryEvents.Count());
    }

    [Fact]
    public void OpeningAtAnEventsDuplicate_FocusesThatPair()
    {
        var (provider, _) = SeedPossibleDuplicate();
        var vm = CreateScreen();
        var page = OpenEvent(provider, vm);

        var item = page.Attention.Single(a => a.Kind == Paperbunkr.App.Services.ContinuityScreen.AttentionKind.Duplicate);
        Assert.Equal("Possible duplicate: Planet Hulk", item.Text);
        page.OpenAttentionCommand.Execute(item);

        Assert.True(vm.IsSuggestionsOpen);
        Assert.Equal(provider, vm.Suggestions.FocusedDuplicateEventId);
    }

    [Fact]
    public async Task MetronSuggestions_CanBeBulkAcceptedAndCreateOneMetronLinkedContinuity()
    {
        int seriesId = SeedSeries("Local Avengers", ("1", 2020));
        Series series;
        using (var context = PaperbunkrDb.CreateContext()) series = context.Series.Single(s => s.Id == seriesId);
        var notifications = new List<string>();
        var screen = CreateScreen(notify: (title, message) => notifications.Add($"{title}: {message}"));
        screen.Suggestions.StageContinuitySuggestions(new[]
        {
            new ContinuitySuggestion(series, null, null, "Earth-616", null, FormatSignalStrength.Strong, "Metron issue universe identity.", MetronUniverseId: 21),
        });

        screen.Suggestions.SelectAllContinuitySuggestionsCommand.Execute(null);
        Assert.True(screen.Suggestions.HasSelectedContinuitySuggestions);
        await screen.Suggestions.AcceptSelectedContinuitySuggestionsCommand.ExecuteAsync(null);
        Assert.True(notifications.Count == 0, string.Join(Environment.NewLine, notifications));
        using var check = PaperbunkrDb.CreateContext();
        var continuity = Assert.Single(check.Continuities);
        Assert.Equal("21", continuity.MetronId);
        Assert.Contains(check.ContinuityMemberships, membership => membership.ContinuityId == continuity.Id && membership.SeriesId == seriesId);
    }

    [Fact]
    public void ProviderUniverseSuggestion_ShowsSourceEvidenceAndOnlyLinksAfterAcceptance()
    {
        int seriesId = SeedSeries("Local Avengers", ("1", 2020), ("2", 2020));
        var suggestion = SeedProviderUniverseLinkSuggestion(seriesId);
        var screen = CreateScreen();

        screen.Suggestions.StageProviderUniverseLinkSuggestions(new[] { suggestion });

        var row = Assert.Single(screen.Suggestions.ProviderUniverseLinkSuggestions);
        Assert.Contains("Metron issue #101", row.SupportingIssues);
        Assert.Contains("VerseDB issue #201", row.SupportingIssues);
        Assert.Contains("Secret Wars (#301)", row.SupportingIssues);
        using (var beforeAccept = PaperbunkrDb.CreateContext())
        {
            Assert.Empty(beforeAccept.Continuities);
            Assert.Empty(beforeAccept.ContinuityMemberships);
        }

        row.AcceptCommand.Execute(null);
        Drain();

        using var context = PaperbunkrDb.CreateContext();
        var continuity = Assert.Single(context.Continuities);
        Assert.Equal("21", ContinuityProviderIdentity.GetExternalId(context, continuity.Id, ComicProvider.Metron));
        Assert.Equal("33", ContinuityProviderIdentity.GetExternalId(context, continuity.Id, ComicProvider.VerseDB));
        Assert.Contains(context.ContinuityMemberships, membership => membership.ContinuityId == continuity.Id && membership.SeriesId == seriesId);
    }

    [Fact]
    public void DismissingProviderUniverseSuggestion_RemembersPairWithoutCreatingMembership()
    {
        int seriesId = SeedSeries("Local Avengers", ("1", 2020), ("2", 2020));
        var suggestion = SeedProviderUniverseLinkSuggestion(seriesId);
        var screen = CreateScreen();
        screen.Suggestions.StageProviderUniverseLinkSuggestions(new[] { suggestion });

        screen.Suggestions.ProviderUniverseLinkSuggestions.Single().DismissCommand.Execute(null);
        Drain();

        Assert.Empty(screen.Suggestions.ProviderUniverseLinkSuggestions);
        using var context = PaperbunkrDb.CreateContext();
        Assert.Empty(context.Continuities);
        Assert.Empty(context.ContinuityMemberships);
        var dismissal = Assert.Single(context.ContinuityUniverseLinkDismissals);
        Assert.Equal("21", dismissal.MetronUniverseId);
        Assert.Equal("33", dismissal.VerseDbUniverseId);
    }

    [Fact]
    public void MetronSuggestions_CanBeBulkDismissedAndRemembered()
    {
        int seriesId = SeedSeries("Local Avengers", ("1", 2020));
        Series series;
        using (var context = PaperbunkrDb.CreateContext()) series = context.Series.Single(s => s.Id == seriesId);
        var screen = CreateScreen();
        screen.Suggestions.StageContinuitySuggestions(new[]
        {
            new ContinuitySuggestion(series, null, null, "Earth-616", null, FormatSignalStrength.Strong, "Metron issue universe identity.", MetronUniverseId: 21),
        });

        screen.Suggestions.SelectAllContinuitySuggestionsCommand.Execute(null);
        screen.Suggestions.DismissSelectedContinuitySuggestionsCommand.Execute(null);
        Drain();

        Assert.Empty(screen.Suggestions.NewContinuitySuggestions);
        using var check = PaperbunkrDb.CreateContext();
        var dismissal = Assert.Single(check.ContinuityMetronSuggestionDismissals);
        Assert.Equal(seriesId, dismissal.SeriesId);
        Assert.Equal(21, dismissal.MetronUniverseId);
    }
}
