using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Paperbunkr.Data.Tests.ComicVine;

[Collection("ScrapeOrchestratorStatics")]
public sealed class ScrapeOrchestratorTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _dbPath;

    public ScrapeOrchestratorTests()
    {
        _testRoot = Directory.CreateTempSubdirectory("clm-scrape-test-").FullName;
        _dbPath = Path.Combine(_testRoot, "test.db");
        ScrapeOrchestrator.ScrapeDelayOverride = TimeSpan.Zero;
    }

    public void Dispose()
    {
        ScrapeOrchestrator.ScrapeDelayOverride = null;
        try { Directory.Delete(_testRoot, recursive: true); } catch (IOException) { }
    }

    private PaperbunkrDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private static IScrapeComicVine Cv(HttpMessageHandler handler)
    {
        var client = new ComicVineClient("KEY", ComicVineRequestPriority.High, new HttpClient(handler));
        return new ScrapeComicVineAdapter(client, client);
    }

    private void Seed(Issue issue)
    {
        using PaperbunkrDbContext context = CreateDbContext();
        if (issue.Series is not null && context.Series.Find(issue.Series.Id) is null)
        {
            context.Series.Add(issue.Series);
        }

        context.Issues.Add(issue);
        context.SaveChanges();
    }

    private const string VolumeSearchJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":"1990","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null}]}
        """;

    private const string EmptyIssueSearchJson = """{"status_code":1,"error":"OK","results":[]}""";

    private const string SingleIssueSearchJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":555,"name":"The Beginning","issue_number":"3","image":null}]}
        """;

    private const string MultiIssueSearchJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":553,"name":"Origins","issue_number":"1","image":null},{"id":555,"name":"The Beginning","issue_number":"3","image":null},{"id":557,"name":"Aftermath","issue_number":"5","image":null}]}
        """;

    private const string IssueDetailsJson =
        """
        {"status_code":1,"error":"OK","results":{"id":555,"name":"The Beginning","issue_number":"3","site_detail_url":"https://comicvine.gamespot.com/batman-3/4000-555/","cover_date":"1990-04-25","store_date":"1990-03-15","description":"<p>Batman <b>fights</b> crime.</p>","volume":{"id":1,"name":"Batman"},"story_arc_credits":[{"id":1,"name":"Zero Year"}],"character_credits":[{"id":2,"name":"Batman"},{"id":3,"name":"Joker"}],"team_credits":[{"id":9,"name":"Bat-Family"}],"location_credits":[{"id":4,"name":"Gotham City"}],"person_credits":[{"name":"Bob Kane","role":"writer"},{"name":"Bill Finger","role":"writer, artist"},{"name":"Jerry Robinson","role":"inker"}]}}
        """;

    private const string ErrorJson = """{"status_code":100,"error":"Simulated failure"}""";

    private static Issue MakeIssue() => new()
    {
        Id = 1,
        SeriesId = 1,
        Series = new Series { Id = 1, Name = "Batman" },
        Number = "3",
        FilePath = "book.cbz",
    };

    [Fact]
    public async Task Auto_choose_applies_the_top_match_without_any_review_callback()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        bool reviewCalled = false;

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => { reviewCalled = true; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.Equal(1, result.Applied);
        Assert.False(reviewCalled);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("DC Comics", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Theory]
    [InlineData(null, false, true, "Series story")]
    [InlineData("My summary", false, true, "My summary")]
    [InlineData(null, true, true, null)]
    [InlineData(null, false, false, null)]
    public async Task ComicVineSeriesDescription_ReachesSeries_WithoutExtraRequest_AndRespectsUserChoices(string? existing, bool locked, bool enabled, string? expected)
    {
        var issue = MakeIssue();
        issue.Series!.Summary = existing;
        issue.Series.LockedFields = locked ? "Summary" : null;
        Seed(issue);
        string response = VolumeSearchJson.Replace("\"start_year\"", "\"description\":\"<p>Series story</p>\",\"start_year\"");
        var source = Cv(new FakeHttpMessageHandler(response, EmptyIssueSearchJson));
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        if (!enabled) settings.EnabledScrapeFields.Remove(ScrapeField.Summary);
        var orchestrator = new ScrapeOrchestrator(source, new ComicVineMatchMemory(CreateDbContext), settings);
        var result = await orchestrator.ScrapeAsync(new[] { issue }, true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);
        Assert.Equal(1, result.Applied);
        using var context = CreateDbContext();
        Assert.Equal(expected, context.Series.Single().Summary);
    }

    [Fact]
    public async Task PendingNumberProposal_StillResolvesTheRightIssue_ForPerIssueDetails()
    {
        var issue = MakeIssue();
        issue.Number = null;
        Seed(issue);
        using (var context = CreateDbContext())
        {
            context.MetadataProposals.Add(new MetadataProposal
            {
                IssueId = issue.Id,
                Field = MetadataProposalField.Number,
                ProposedValue = "3",
                Status = MetadataProposalStatus.Pending,
            });
            context.SaveChanges();
        }

        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, MultiIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext);

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context2 = CreateDbContext();
        var saved = context2.Issues.Single(i => i.Id == issue.Id);
        Assert.Equal("The Beginning", saved.Title);
        Assert.Equal("Zero Year", saved.StoryArc);
    }

    [Fact]
    public async Task Scrape_WritesCount_AndTheForkFields_IncludingRealArcReadingOrder()
    {
        const string arcJson = """{"status_code":1,"error":"OK","results":{"id":1,"name":"Zero Year","issues":[{"id":555},{"id":600}]}}""";
        const string arcDatesJson =
            """
            {"status_code":1,"error":"OK","results":[
              {"id":555,"issue_number":"3","store_date":"1990-03-15","cover_date":"1990-04-25"},
              {"id":600,"issue_number":"1","store_date":"1990-01-01","cover_date":"1990-02-01"}]}
            """;
        var issue = MakeIssue();
        Seed(issue);
        var handler = new FakeHttpMessageHandler(VolumeSearchJson, SingleIssueSearchJson, IssueDetailsJson, arcJson, arcDatesJson);
        var orchestrator = new ScrapeOrchestrator(Cv(handler), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings { AutoChooseTopMatch = true });

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        var saved = context.Issues.Single(i => i.Id == issue.Id);
        Assert.Equal(50, saved.Count);
        Assert.Equal("Batman", saved.MainCharacterOrTeam);
        Assert.Equal("Zero Year", saved.SeriesGroup);
        Assert.Equal("2", saved.StoryArcNumber);
        Assert.Equal("2", saved.AlternateNumber);
        Assert.Equal(2, saved.AlternateCount);
        Assert.Contains(handler.RequestedUrls, u => u.Contains("story_arc/4045-1"));
    }

    [Fact]
    public async Task AcceptedNumberProposal_NotIncludedOnTheLoadedIssue_StillResolvesTheRightIssue()
    {
        var issue = MakeIssue();
        issue.Number = null;
        Seed(issue);
        using (var context = CreateDbContext())
        {
            context.MetadataProposals.Add(new MetadataProposal
            {
                IssueId = issue.Id,
                Field = MetadataProposalField.Number,
                ProposedValue = "3",
                Status = MetadataProposalStatus.Accepted,
            });
            context.SaveChanges();
        }

        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, MultiIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext);

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context2 = CreateDbContext();
        var saved = context2.Issues.Single(i => i.Id == issue.Id);
        Assert.Equal("The Beginning", saved.Title);
        Assert.Equal("Zero Year", saved.StoryArc);
    }

    private sealed class FakeMetron : IScrapeComicVine
    {
        public int Searches { get; private set; }

        public Task<IReadOnlyList<ComicVineVolumeSearchResult>> SearchVolumesAsync(string query, int page = 1, CancellationToken cancellationToken = default)
        {
            Searches++;
            return Task.FromResult<IReadOnlyList<ComicVineVolumeSearchResult>>(page > 1 ? Array.Empty<ComicVineVolumeSearchResult>()
                : new[] { new ComicVineVolumeSearchResult(900, "Batman", "1990", "Metron House", 50, null) });
        }

        public Task<ComicVineVolumeDetails?> GetVolumeDetailsAsync(int volumeId, CancellationToken cancellationToken = default) => Task.FromResult<ComicVineVolumeDetails?>(null);

        public Task<IReadOnlyList<ComicVineIssueSummary>> SearchIssuesAsync(int volumeId, int page = 1, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(Array.Empty<ComicVineIssueSummary>());

        public Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken = default) => Task.FromResult<ComicVineIssueDetails?>(null);
    }

    [Fact]
    public async Task SwitchingProviderInTheReviewDialog_MovesTheRestOfTheRunToThatSource_WithItsOwnMatchMemory()
    {
        var first = MakeIssue();
        var second = new Issue { Id = 2, SeriesId = 1, Number = "4", FilePath = "book2.cbz" };
        Seed(first);
        Seed(second);
        second.Series = first.Series;
        var metron = new FakeMetron();
        var orchestrator = new ScrapeOrchestrator(
            Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson)),
            new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings(), ComicProvider.ComicVine,
            p => p == ComicProvider.Metron ? (metron, new ComicVineMatchMemory(CreateDbContext, ComicProvider.Metron)) : null);
        var providersSeenByReview = new List<ComicProvider>();

        var result = await orchestrator.ScrapeAsync(
            new[] { first, second }, isInteractive: true,
            async (_, _, _, search, ct) =>
            {
                if (orchestrator.Provider == ComicProvider.ComicVine)
                {
                    Assert.True(orchestrator.TrySwitchProvider(ComicProvider.Metron));
                }

                providersSeenByReview.Add(orchestrator.Provider);
                var results = await search("Batman", ct);
                return results[0].Volume;
            },
            CreateDbContext);

        Assert.Equal(2, result.Applied);
        Assert.Equal(new[] { ComicProvider.Metron, ComicProvider.Metron }, providersSeenByReview);
        Assert.Equal(3, metron.Searches);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("Metron House", context.Issues.Single(i => i.Id == 2).Publisher);
        Assert.All(context.Issues.ToList(), i => Assert.Equal(ComicProvider.Metron, i.MetadataSource));
        Assert.Equal(0, context.ComicVineMatchMemories.Count(m => m.Provider == ComicProvider.ComicVine));
        Assert.Equal(1, context.ComicVineMatchMemories.Count(m => m.Provider == ComicProvider.Metron));
    }

    private static ComicVineVolumeSearchResult Run(int id, string name, int startYear, int count) =>
        new(id, name, startYear.ToString(System.Globalization.CultureInfo.InvariantCulture), "Marvel", count, null);

    private sealed class ListSource(params ComicVineVolumeSearchResult[] volumes) : IScrapeComicVine
    {
        public Task<IReadOnlyList<ComicVineVolumeSearchResult>> SearchVolumesAsync(string query, int page = 1, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComicVineVolumeSearchResult>>(page > 1 ? Array.Empty<ComicVineVolumeSearchResult>() : volumes);

        public Task<ComicVineVolumeDetails?> GetVolumeDetailsAsync(int volumeId, CancellationToken cancellationToken = default) => Task.FromResult<ComicVineVolumeDetails?>(null);

        public Task<IReadOnlyList<ComicVineIssueSummary>> SearchIssuesAsync(int volumeId, int page = 1, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComicVineIssueSummary>>(Array.Empty<ComicVineIssueSummary>());

        public Dictionary<int, string> IssueTitles { get; } = new();

        public Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken = default)
        {
            var none = new ComicVineDatePart(null, null, null);
            return Task.FromResult(IssueTitles.TryGetValue(issueId, out string? title)
                ? new ComicVineIssueDetails(issueId, volumes[0].Id, volumes[0].Name, "3", title, null, none, none, null,
                    Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineIdName>(), Array.Empty<ComicVineCredit>())
                : null);
        }
    }

    [Fact]
    public async Task Pausing_holds_the_next_book_until_resumed_and_each_outcome_is_reported_as_it_happens()
    {
        var first = MakeIssue();
        var second = new Issue { Id = 2, SeriesId = 1, Number = "4", FilePath = "book2.cbz" };
        Seed(first);
        Seed(second);
        second.Series = first.Series;
        var orchestrator = new ScrapeOrchestrator(new ListSource(Run(10, "Batman", 2018, 66)), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings());
        var reported = new List<ScrapeBookOutcome>();
        orchestrator.OutcomeRecorded = reported.Add;
        int started = 0;

        var run = orchestrator.ScrapeAsync(new[] { first, second }, isInteractive: false, interactiveReview: null, CreateDbContext,
            onProgress: (_, _, index, _, _) =>
            {
                started = index;
                if (index == 1)
                {
                    orchestrator.Pause();
                }
            });
        await Task.Delay(300);

        Assert.True(orchestrator.IsPaused);
        Assert.Equal(1, started);
        Assert.False(run.IsCompleted);
        Assert.Single(reported);

        orchestrator.Resume();
        var result = await run;

        Assert.False(orchestrator.IsPaused);
        Assert.Equal(2, started);
        Assert.Equal(result.Outcomes, reported);
    }

    [Fact]
    public async Task Choosing_a_run_and_its_issue_applies_that_issue_without_the_issue_dialog()
    {
        var issue = MakeIssue();
        Seed(issue);
        var source = new ListSource(Run(10, "Batman", 2018, 66));
        source.IssueTitles[555] = "The Beginning";
        var orchestrator = new ScrapeOrchestrator(source, new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings { ConfirmIssueMatch = true });
        bool issueDialogShown = false;

        var result = await orchestrator.ScrapeWithMatchAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => Task.FromResult<MatchChoice?>(new MatchChoice(candidates[0].Volume, new ComicVineIssueSummary(555, "3", "The Beginning", null))),
            CreateDbContext,
            interactiveIssueReview: (_, _, _, _, _) => { issueDialogShown = true; return Task.FromResult(ComicVineIssueReviewResult.Skipped); });

        Assert.Equal(1, result.Applied);
        Assert.False(issueDialogShown);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("The Beginning", context.Issues.Single(i => i.Id == issue.Id).Title);
    }

    [Fact]
    public async Task An_unticked_field_is_left_as_it_was_when_the_previewed_match_is_applied()
    {
        var issue = MakeIssue();
        issue.Title = "My own title";
        Seed(issue);
        var source = new ListSource(Run(10, "Batman", 2018, 66));
        source.IssueTitles[555] = "The Beginning";
        var orchestrator = new ScrapeOrchestrator(source, new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings()) { DryRun = true };

        await orchestrator.ScrapeWithMatchAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => Task.FromResult<MatchChoice?>(new MatchChoice(candidates[0].Volume, new ComicVineIssueSummary(555, "3", "The Beginning", null))),
            CreateDbContext);

        var proposal = Assert.Single(orchestrator.Proposals);
        Assert.Contains(proposal.Changes, c => c.Field == "Title" && c.After == "The Beginning");
        Assert.Contains(proposal.Changes, c => c.Field == "Source");
        using (var untouched = CreateDbContext())
        {
            Assert.Equal("My own title", untouched.Issues.Single(i => i.Id == issue.Id).Title);
        }

        var applied = await orchestrator.ApplyProposalsAsync(orchestrator.Proposals, CreateDbContext,
            new Dictionary<int, IReadOnlySet<string>> { [issue.Id] = new HashSet<string> { "Title" } });

        Assert.Equal(new[] { issue.Id }, applied);
        using var context = CreateDbContext();
        var saved = context.Issues.Single(i => i.Id == issue.Id);
        Assert.Equal("My own title", saved.Title);
        Assert.Equal(ComicProvider.ComicVine, saved.MetadataSource);
    }

    [Fact]
    public async Task Corrected_number_and_year_rescore_the_search_and_are_saved_to_the_book()
    {
        var issue = new Issue { Id = 1, SeriesId = 1, Series = new Series { Id = 1, Name = "Batman" }, Number = "2025", Year = 2026, FilePath = "Batman #01.cbz" };
        Seed(issue);
        var orchestrator = new ScrapeOrchestrator(new ListSource(Run(10, "Batman", 2027, 3)), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings { ConfirmIssueMatch = false });
        RankedSearch? first = null;
        RankedSearch? corrected = null;

        await orchestrator.ScrapeWithMatchAsync(
            new[] { issue }, isInteractive: true,
            async (_, name, candidates, search, ct) =>
            {
                first = candidates;
                corrected = await search(name, ct, new BookFacts("1", 2027));
                return new MatchChoice(corrected[0].Volume, null, new BookFacts("1", 2027));
            },
            CreateDbContext);

        Assert.True(first![0].Match.IsUnlikely);
        Assert.Equal("Batman #1", corrected!.BookLabel);
        Assert.Equal(2027, corrected.ScoredYear);
        Assert.False(corrected[0].Match.IsUnlikely);
        using PaperbunkrDbContext context = CreateDbContext();
        var saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("1", saved.Number);
        Assert.Equal(2027, saved.Year);
    }

    [Fact]
    public void The_match_screens_grouping_and_columns_are_remembered()
    {
        using (var context = CreateDbContext())
        {
            new ScrapeSettings { MatchGroupMode = MatchGroupMode.Likely, MatchColumns = ["Series", "Status", "Match"] }.Save(context);
        }

        using var reload = CreateDbContext();
        var loaded = ScrapeSettings.Load(reload);
        Assert.Equal(MatchGroupMode.Likely, loaded.MatchGroupMode);
        Assert.Equal(new[] { "Series", "Status", "Match" }, loaded.MatchColumns);
    }

    [Fact]
    public async Task A_year_typed_into_the_review_search_is_used_to_rank_the_results()
    {
        int currentYear = DateTime.UtcNow.Year;
        var issue = new Issue { Id = 1, SeriesId = 1, Series = new Series { Id = 1, Name = "Avengers" }, Number = "1", Year = currentYear - 2, FilePath = "Avengers #01.cbz" };
        Seed(issue);
        var orchestrator = new ScrapeOrchestrator(
            new ListSource(Run(10, "Avengers", currentYear - 5, 36), Run(20, "Avengers", currentYear, 3)),
            new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings());
        RankedSearch? first = null;
        RankedSearch? afterTypedYear = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            async (_, _, candidates, search, ct) =>
            {
                first = candidates;
                afterTypedYear = await search($"Avengers ({currentYear})", ct);
                return null;
            },
            CreateDbContext);

        Assert.Equal(10, first![0].Volume.Id);
        Assert.Equal(currentYear - 2, first.ScoredYear);
        Assert.Equal("Avengers #1", first.BookLabel);
        Assert.True(first.Single(c => c.Volume.Id == 20).Match.IsUnlikely);
        Assert.Equal(20, afterTypedYear![0].Volume.Id);
        Assert.Equal(currentYear, afterTypedYear.ScoredYear);
    }

    [Fact]
    public async Task A_filename_proposal_from_an_older_name_of_the_file_is_ignored()
    {
        var issue = new Issue { Id = 1, SeriesId = 1, Series = new Series { Id = 1, Name = "Batman" }, FilePath = @"D:\Comics\Batman (2027)\Batman #01 - Men of Vision.cbz" };
        Seed(issue);
        using (var context = CreateDbContext())
        {
            context.MetadataProposals.AddRange(
                new MetadataProposal { IssueId = 1, Field = MetadataProposalField.Number, ProposedValue = "2025", Status = MetadataProposalStatus.Accepted, Source = MetadataProposalSource.FilenameParser },
                new MetadataProposal { IssueId = 1, Field = MetadataProposalField.Year, ProposedValue = "2026", Status = MetadataProposalStatus.Accepted, Source = MetadataProposalSource.FilenameParser });
            context.SaveChanges();
        }

        var orchestrator = new ScrapeOrchestrator(new ListSource(Run(10, "Batman", 2027, 3)), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings());
        RankedSearch? offered = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { offered = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.Equal("Batman #1", offered!.BookLabel);
        Assert.Equal(2026, offered.ScoredYear);
        Assert.False(offered[0].Match.IsUnlikely);
    }

    [Fact]
    public async Task A_collected_edition_carries_a_format_reason()
    {
        var issue = new Issue { Id = 1, SeriesId = 1, Series = new Series { Id = 1, Name = "Avengers" }, Number = "1", FilePath = "Avengers TPB #01.cbz" };
        Seed(issue);
        var orchestrator = new ScrapeOrchestrator(
            new ListSource(Run(10, "Avengers", 2018, 66), Run(11, "Avengers TPB", 2018, 8)),
            new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings());
        RankedSearch? offered = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { offered = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        var collected = offered!.Single(c => c.Volume.Id == 11).Match.Reasons.Single(r => r.Kind == ScoreReasonKind.Format);
        var singles = offered!.Single(c => c.Volume.Id == 10).Match.Reasons.Single(r => r.Kind == ScoreReasonKind.Format);
        Assert.Equal(15, collected.Points);
        Assert.Equal(-5, singles.Points);
        Assert.Equal(offered!.Single(c => c.Volume.Id == 11).Match.Reasons.Sum(r => r.Points), offered!.Single(c => c.Volume.Id == 11).Score);
    }

    [Fact]
    public async Task The_result_cap_keeps_an_exact_title_that_scored_below_it_at_the_end_of_the_list()
    {
        int currentYear = DateTime.UtcNow.Year;
        var issue = new Issue { Id = 1, SeriesId = 1, Series = new Series { Id = 1, Name = "Avengers" }, Number = "1", Year = currentYear - 3, FilePath = "Avengers #01.cbz" };
        Seed(issue);
        var orchestrator = new ScrapeOrchestrator(
            new ListSource(
                Run(10, "Avengers Academy", currentYear - 10, 39),
                Run(11, "Avengers World", currentYear - 10, 21),
                Run(12, "Avengers Arena", currentYear - 10, 18),
                Run(20, "Avengers", currentYear, 3)),
            new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings { MaxSearchResults = 2 });
        IReadOnlyList<int>? offered = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) =>
            {
                offered = candidates.Select(c => c.Volume.Id).ToList();
                return Task.FromResult<ComicVineVolumeSearchResult?>(null);
            },
            CreateDbContext);

        Assert.NotNull(offered);
        Assert.Equal(3, offered!.Count);
        Assert.Equal(20, offered[^1]);
    }

    [Fact]
    public void SwitchingToASourceThatCannotBeBuilt_LeavesTheRunWhereItWas()
    {
        var orchestrator = new ScrapeOrchestrator(new FakeMetron(), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings(), ComicProvider.ComicVine, _ => null);
        Assert.False(orchestrator.TrySwitchProvider(ComicProvider.Metron));
        Assert.Equal(ComicProvider.ComicVine, orchestrator.Provider);
        Assert.True(orchestrator.TrySwitchProvider(ComicProvider.ComicVine));
        Assert.False(new ScrapeOrchestrator(new FakeMetron(), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings()).TrySwitchProvider(ComicProvider.Metron));
    }

    [Fact]
    public async Task The_volume_is_the_series_start_year_never_the_sources_volume_id()
    {
        var issue = MakeIssue();
        issue.Volume = "77691";
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var orchestrator = new ScrapeOrchestrator(comicVine, new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings { AutoChooseTopMatch = true });

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("1990", context.Issues.Single(i => i.Id == 1).Volume);
    }

    [Fact]
    public async Task An_unknown_start_year_leaves_the_volume_alone_and_overwrite_off_keeps_a_real_one()
    {
        const string noYear = """{"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":null,"publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null}]}""";
        var first = MakeIssue();
        first.Volume = "2";
        Seed(first);
        var orchestrator = new ScrapeOrchestrator(Cv(new FakeHttpMessageHandler(noYear, EmptyIssueSearchJson)), new ComicVineMatchMemory(CreateDbContext), new ScrapeSettings { AutoChooseTopMatch = true });
        await orchestrator.ScrapeAsync(new[] { first }, isInteractive: true, (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);
        using (PaperbunkrDbContext context = CreateDbContext())
        {
            Assert.Equal("2", context.Issues.Single(i => i.Id == 1).Volume);
        }

        var second = new Issue { Id = 2, SeriesId = 1, Number = "4", FilePath = "book2.cbz", Volume = "3" };
        Seed(second);
        var keep = new ScrapeOrchestrator(Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson)), new ComicVineMatchMemory(CreateDbContext),
            new ScrapeSettings { AutoChooseTopMatch = true, OverwriteExisting = false });
        second.Series = first.Series;
        await keep.ScrapeAsync(new[] { second }, isInteractive: true, (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);
        using (PaperbunkrDbContext context = CreateDbContext())
        {
            Assert.Equal("3", context.Issues.Single(i => i.Id == 2).Volume);
        }
    }

    [Fact]
    public async Task Interactive_review_applies_whatever_the_user_chose()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(candidates[0].Volume),
            CreateDbContext);

        Assert.Equal(1, result.Applied);
    }

    [Fact]
    public async Task Interactive_review_skipping_applies_nothing()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true, (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);

        Assert.Equal(0, result.Applied);
    }

    [Fact]
    public async Task Non_interactive_run_with_auto_choose_off_skips_rather_than_hanging()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: false, interactiveReview: null, CreateDbContext);

        Assert.Equal(0, result.Applied);
    }

    [Fact]
    public async Task A_disabled_scrape_field_is_never_written_even_when_the_match_has_a_value()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true, EnabledScrapeFields = new HashSet<ScrapeField>() };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Null(context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Fact]
    public async Task OverwriteExisting_false_does_not_replace_an_already_populated_field()
    {
        Issue issue = MakeIssue();
        issue.Publisher = "Existing Publisher";
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true, OverwriteExisting = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("Existing Publisher", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Fact]
    public async Task A_chosen_match_is_recorded_in_the_match_memory_for_future_priorscore_boosts()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.True(matchMemory.WasChosen(ComicVineMatchMemory.NormalizeSearchKey("Batman"), 1));
    }

    private const string VertigoVolumeSearchJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":"1990","publisher":{"name":"Vertigo"},"count_of_issues":50,"image":null}]}
        """;

    [Fact]
    public async Task Applied_publisher_is_resolved_through_the_static_imprint_table()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VertigoVolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("DC Comics", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Fact]
    public async Task ConvertImprints_false_reproduces_CEs_real_off_behavior()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VertigoVolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true, ConvertImprints = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("Vertigo", saved.Publisher);
        Assert.Null(saved.Imprint);
    }

    [Fact]
    public async Task PublisherAliases_applies_to_both_the_resolved_publisher_and_the_imprint()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VertigoVolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings
        {
            AutoChooseTopMatch = true,
            PublisherAliases = new Dictionary<string, string> { ["DC Comics"] = "DC", ["Vertigo"] = "Vertigo (DC)" },
        };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("DC", saved.Publisher);
        Assert.Equal("Vertigo (DC)", saved.Imprint);
    }

    [Fact]
    public async Task A_users_imprint_override_wins_over_the_static_table()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VertigoVolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings
        {
            AutoChooseTopMatch = true,
            ImprintOverrides = new Dictionary<string, string> { ["Vertigo"] = "My Custom Publisher" },
        };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("My Custom Publisher", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    private const string MultiYearVolumeSearchJson =
        """
        {"status_code":1,"error":"OK","results":[
            {"id":1,"name":"Batman","start_year":"1940","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null},
            {"id":2,"name":"Batman","start_year":"2011","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null}
        ]}
        """;

    [Fact]
    public async Task IgnoreVolumesBeforeYear_drops_candidates_older_than_the_cutoff()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(MultiYearVolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoreVolumesBeforeYear = 2000 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Single(seen!);
        Assert.Equal(2, seen![0].Volume.Id);
    }

    [Fact]
    public async Task IgnoreVolumesAfterYear_drops_candidates_newer_than_the_cutoff()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(MultiYearVolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoreVolumesAfterYear = 2000 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Single(seen!);
        Assert.Equal(1, seen![0].Volume.Id);
    }

    [Fact]
    public async Task IgnoreVolumesBeforeAndAfterYear_together_keep_only_the_in_range_candidate()
    {
        const string threeYearVolumeSearchJson =
            """
            {"status_code":1,"error":"OK","results":[
                {"id":1,"name":"Batman","start_year":"1940","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null},
                {"id":2,"name":"Batman","start_year":"1990","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null},
                {"id":3,"name":"Batman","start_year":"2011","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null}
            ]}
            """;
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(threeYearVolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoreVolumesBeforeYear = 1950, IgnoreVolumesAfterYear = 2000 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Single(seen!);
        Assert.Equal(2, seen![0].Volume.Id);
    }

    [Fact]
    public async Task NeverIgnoreThreshold_bypasses_the_year_filter_for_a_long_running_series()
    {
        const string longRunningOldVolumeJson =
            """{"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":"1940","publisher":{"name":"DC Comics"},"count_of_issues":900,"image":null}]}""";
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(longRunningOldVolumeJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoreVolumesBeforeYear = 2000, NeverIgnoreThreshold = 500 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Single(seen!);
        Assert.Equal(1, seen![0].Volume.Id);
    }

    [Fact]
    public async Task NeverIgnoreThreshold_does_not_bypass_a_series_below_the_threshold()
    {
        const string shortOldVolumeJson =
            """{"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":"1940","publisher":{"name":"DC Comics"},"count_of_issues":10,"image":null}]}""";
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(shortOldVolumeJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoreVolumesBeforeYear = 2000, NeverIgnoreThreshold = 500 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Empty(seen!);
    }

    [Fact]
    public async Task IgnoredPublishers_drops_a_matching_candidate_case_and_whitespace_insensitively()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(MultiYearVolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoredPublishers = new HashSet<string> { " dc comics " } };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Empty(seen!);
    }

    [Fact]
    public async Task IgnoredPublishers_never_excludes_a_series_meeting_the_never_ignore_threshold()
    {
        const string bigDcVolumeJson =
            """{"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":"1990","publisher":{"name":"DC Comics"},"count_of_issues":900,"image":null}]}""";
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(bigDcVolumeJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoredPublishers = new HashSet<string> { "DC Comics" }, NeverIgnoreThreshold = 500 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Single(seen!);
    }

    [Fact]
    public async Task IgnoredSearchTerms_are_stripped_whole_word_from_the_outgoing_search_query()
    {
        var issue = MakeIssue();
        issue.Series!.Name = "The Batman Annual";
        Seed(issue);
        var handler = new FakeHttpMessageHandler(VolumeSearchJson);
        var comicVine = Cv(handler);
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoredSearchTerms = new HashSet<string> { "the", "annual" } };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext);

        string requestedUrl = Assert.Single(handler.RequestedUrls);
        Assert.Contains("Batman", requestedUrl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Annual", requestedUrl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("query=The", requestedUrl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SeriesSearch_UsesTheFuzzySearchEndpoint_AndRetriesWithNumberWordsWhenEmpty()
    {
        var issue = MakeIssue();
        issue.Series!.Name = "Fantastic 4";
        Seed(issue);
        var handler = new FakeHttpMessageHandler(EmptyIssueSearchJson, VolumeSearchJson);
        var orchestrator = new ScrapeOrchestrator(Cv(handler), new ComicVineMatchMemory(CreateDbContext),
            new ScrapeSettings { AutoChooseTopMatch = false });

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null), CreateDbContext);

        Assert.Equal(2, handler.RequestedUrls.Count);
        Assert.All(handler.RequestedUrls, u => Assert.Contains("/api/search/", u));
        Assert.Contains("query=fantastic 4", handler.RequestedUrls[0]);
        Assert.Contains("query=fantastic four", handler.RequestedUrls[1]);
    }

    [Fact]
    public async Task IgnoredSearchTerms_only_strips_plain_alphanumeric_entries()
    {
        var issue = MakeIssue();
        issue.Series!.Name = "Sci-Fi Batman";
        Seed(issue);
        var handler = new FakeHttpMessageHandler(VolumeSearchJson);
        var comicVine = Cv(handler);
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, IgnoredSearchTerms = new HashSet<string> { "sci-fi" } };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext);

        string requestedUrl = Assert.Single(handler.RequestedUrls);
        Assert.Contains("Sci-Fi", requestedUrl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MaxSearchResults_caps_the_number_of_candidates_considered()
    {
        const string json = """
            {"status_code":1,"error":"OK","results":[
                {"id":1,"name":"Batman","start_year":"1940","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null},
                {"id":2,"name":"Batman Beyond","start_year":"2011","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null}
            ]}
            """;
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(json));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, MaxSearchResults = 1 };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.NotNull(seen);
        Assert.Single(seen!);
    }

    [Fact]
    public async Task MaxSearchResults_keeps_the_best_scoring_candidates_not_the_first_to_arrive()
    {
        const string json = """
            {"status_code":1,"error":"OK","results":[
                {"id":7,"name":"Batman Beyond","start_year":"2010","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null},
                {"id":2,"name":"Batman","start_year":"2011","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":null}
            ]}
            """;
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(json));
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, MaxSearchResults = 1 };
        var orchestrator = new ScrapeOrchestrator(comicVine, new ComicVineMatchMemory(CreateDbContext), settings);
        IReadOnlyList<ScoredVolume>? seen = null;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => { seen = candidates; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.Equal(2, Assert.Single(seen!).Volume.Id);
    }

    [Fact]
    public async Task Full_field_apply_writes_every_per_issue_field_from_the_matched_issue()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, SingleIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("3", saved.Number);
        Assert.Equal("The Beginning", saved.Title);
        Assert.Equal("Batman fights crime.", saved.Summary);
        Assert.Equal("https://comicvine.gamespot.com/batman-3/4000-555/", saved.Web);
        Assert.Equal("Zero Year", saved.StoryArc);
        Assert.Equal("Batman, Joker", saved.Characters);
        Assert.Equal("Bat-Family", saved.Teams);
        Assert.Equal("Gotham City", saved.Locations);
        Assert.Equal(1990, saved.Year);
        Assert.Equal(4, saved.Month);
        Assert.Equal(25, saved.Day);
        Assert.Equal(new DateTime(1990, 3, 15), saved.ReleasedTime);
        Assert.Equal("Bob Kane, Bill Finger", saved.Writer);
        Assert.Equal("Bill Finger", saved.Penciller);
        Assert.Equal("Bill Finger, Jerry Robinson", saved.Inker);
    }

    [Fact]
    public async Task Scrape_PersistsComicVineIdentity_ForBothTheSeriesAndTheMatchedIssue()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, SingleIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        var seriesExternalId = context.ComicMetadataExternalIds.Single(e => e.EntityKind == ComicMetadataEntityKind.Series);
        Assert.Equal(saved.SeriesId, seriesExternalId.EntityId);
        Assert.Equal(ComicProvider.ComicVine, seriesExternalId.Provider);
        var issueExternalId = context.ComicMetadataExternalIds.Single(e => e.EntityKind == ComicMetadataEntityKind.Issue);
        Assert.Equal(saved.Id, issueExternalId.EntityId);
        Assert.Equal("555", issueExternalId.ExternalId);
    }

    [Fact]
    public async Task Imprint_field_gets_the_raw_publisher_name_while_Publisher_gets_the_resolved_parent()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VertigoVolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("DC Comics", saved.Publisher);
        Assert.Equal("Vertigo", saved.Imprint);
    }

    [Fact]
    public async Task Series_name_is_corrected_to_the_chosen_volumes_own_name()
    {
        var issue = MakeIssue();
        issue.Series!.Name = "batman (typo capitalization)";
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("Batman", context.Series.Single(s => s.Id == 1).Name);
    }

    [Fact]
    public async Task A_single_issue_volume_matches_regardless_of_the_books_own_number()
    {
        const string oneShotIssueSearchJson = """{"status_code":1,"error":"OK","results":[{"id":555,"name":"The Beginning","issue_number":"1","image":null}]}""";
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, oneShotIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("The Beginning", context.Issues.Single(i => i.Id == 1).Title);
    }

    [Fact]
    public async Task No_matching_issue_number_in_the_volume_still_applies_volume_level_fields_only()
    {
        const string nonMatchingIssueSearchJson =
            """{"status_code":1,"error":"OK","results":[{"id":555,"name":"Different Issue","issue_number":"99","image":null},{"id":556,"name":"Another","issue_number":"100","image":null}]}""";
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, nonMatchingIssueSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("DC Comics", saved.Publisher);
        Assert.Null(saved.Title);
    }

    [Fact]
    public async Task A_network_failure_during_the_per_issue_lookup_still_applies_volume_level_fields()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, ErrorJson, ErrorJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("DC Comics", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    private const string TwoIssueSearchJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":1,"name":"[Untitled]","issue_number":"1","image":null},{"id":2,"name":"Death of the Dream","issue_number":"2","image":null}]}
        """;

    [Fact]
    public async Task LoadIssuesAsync_stops_and_deduplicates_when_ComicVine_repeats_the_last_page_instead_of_returning_empty()
    {
        var comicVine = Cv(new FakeHttpMessageHandler(TwoIssueSearchJson, TwoIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, new ScrapeSettings());

        IReadOnlyList<ComicVineIssueSummary> issues = await orchestrator.LoadIssuesAsync(1);

        Assert.Equal(2, issues.Count);
        Assert.Equal(new[] { 1, 2 }, issues.Select(i => i.Id));
    }

    [Fact]
    public async Task OnProgress_fires_once_per_book_with_the_correct_total_and_index()
    {
        var issue1 = MakeIssue();
        var issue2 = new Issue { Id = 2, SeriesId = 1, Number = "4", FilePath = "book2.cbz" };
        Seed(issue1);
        using (PaperbunkrDbContext context = CreateDbContext())
        {
            context.Issues.Add(issue2);
            context.SaveChanges();
        }

        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, EmptyIssueSearchJson, VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        var progress = new List<(int Total, int Index, int IssueId)>();

        await orchestrator.ScrapeAsync(
            new[] { issue1, issue2 }, isInteractive: true, null, CreateDbContext,
            onProgress: (phase, total, index, issue, bookLabel) => progress.Add((total, index, issue.Id)));

        Assert.Equal(new[] { (2, 1, 1), (2, 2, 2) }, progress);
    }

    [Fact]
    public async Task ScrapeDelayMs_waits_between_books_but_never_before_the_first_or_after_the_last()
    {
        var issue1 = MakeIssue();
        var issue2 = new Issue { Id = 2, SeriesId = 1, Number = "4", FilePath = "book2.cbz" };
        Seed(issue1);
        using (PaperbunkrDbContext context = CreateDbContext())
        {
            context.Issues.Add(issue2);
            context.SaveChanges();
        }

        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, EmptyIssueSearchJson, VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        ScrapeOrchestrator.DelayInvocationCount = 0;

        await orchestrator.ScrapeAsync(new[] { issue1, issue2 }, isInteractive: true, null, CreateDbContext);

        Assert.Equal(1, ScrapeOrchestrator.DelayInvocationCount);
    }

    [Fact]
    public async Task ConfirmIssueMatch_true_routes_through_the_interactive_issue_dialog_and_applies_the_confirmed_issue()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, SingleIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, ConfirmIssueMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(candidates[0].Volume),
            CreateDbContext,
            interactiveIssueReview: (_, _, issues, autoMatched, _) =>
                Task.FromResult(ComicVineIssueReviewResult.Confirmed(autoMatched ?? issues[0])));

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("The Beginning", context.Issues.Single(i => i.Id == 1).Title);
    }

    [Fact]
    public async Task ConfirmIssueMatch_true_with_skipped_outcome_applies_volume_level_fields_only()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, SingleIssueSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, ConfirmIssueMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(candidates[0].Volume),
            CreateDbContext,
            interactiveIssueReview: (_, _, _, _, _) => Task.FromResult(ComicVineIssueReviewResult.Skipped));

        Assert.Equal(1, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        Issue saved = context.Issues.Single(i => i.Id == 1);
        Assert.Equal("DC Comics", saved.Publisher);
        Assert.Null(saved.Title);
    }

    [Fact]
    public async Task ConfirmIssueMatch_true_with_went_back_outcome_re_shows_the_series_dialog_for_the_same_book()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, SingleIssueSearchJson, EmptyIssueSearchJson, VolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, ConfirmIssueMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        int seriesReviewCalls = 0;
        int issueReviewCalls = 0;

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) =>
            {
                seriesReviewCalls++;
                return Task.FromResult(seriesReviewCalls == 1 ? candidates[0].Volume : null);
            },
            CreateDbContext,
            interactiveIssueReview: (_, _, _, _, _) =>
            {
                issueReviewCalls++;
                return Task.FromResult(ComicVineIssueReviewResult.WentBack);
            });

        Assert.Equal(0, result.Applied);
        Assert.Equal(2, seriesReviewCalls);
        Assert.Equal(1, issueReviewCalls);
    }

    [Fact]
    public async Task ConfirmIssueMatch_false_never_calls_the_interactive_issue_delegate()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false, ConfirmIssueMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        bool issueDialogShown = false;

        await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(candidates[0].Volume),
            CreateDbContext,
            interactiveIssueReview: (_, _, _, _, _) => { issueDialogShown = true; return Task.FromResult(ComicVineIssueReviewResult.Skipped); });

        Assert.False(issueDialogShown);
    }

    [Fact]
    public async Task Numeric_issue_number_matching_tolerates_leading_zero_differences()
    {
        const string paddedIssueSearchJson = """{"status_code":1,"error":"OK","results":[{"id":555,"name":"The Beginning","issue_number":"03","image":null},{"id":556,"name":"Other","issue_number":"04","image":null}]}""";
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, paddedIssueSearchJson, IssueDetailsJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("The Beginning", context.Issues.Single(i => i.Id == 1).Title);
    }

    private static byte[] TopLightBottomDarkCover(int size = 64)
    {
        using var image = new Image<Rgba32>(size, size);
        var light = new Rgba32(240, 240, 240);
        var dark = new Rgba32(15, 15, 15);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                image[x, y] = y < size / 2 ? light : dark;
            }
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static byte[] BottomLightTopDarkCover(int size = 64)
    {
        using var image = new Image<Rgba32>(size, size);
        var light = new Rgba32(240, 240, 240);
        var dark = new Rgba32(15, 15, 15);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                image[x, y] = y < size / 2 ? dark : light;
            }
        }

        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private const string VolumeSearchWithImageJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":1,"name":"Batman","start_year":"1990","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":{"medium_url":"http://fake.test/cover.png"}}]}
        """;

    [Fact]
    public async Task Cover_hash_gate_passes_and_auto_applies_without_review_when_covers_match()
    {
        var issue = MakeIssue();
        Seed(issue);
        string localCoverPath = Path.Combine(_testRoot, "local-cover.png");
        File.WriteAllBytes(localCoverPath, TopLightBottomDarkCover());
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchWithImageJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings, getCoverPath: _ => localCoverPath);
        HttpClient original = ScrapeOrchestrator.CoverHttp;
        ScrapeOrchestrator.CoverHttp = new HttpClient(new FakeImageHttpMessageHandler(TopLightBottomDarkCover()));
        bool reviewCalled = false;

        ScrapeBatchResult result;
        try
        {
            result = await orchestrator.ScrapeAsync(
                new[] { issue }, isInteractive: true,
                (_, _, _, _, _) => { reviewCalled = true; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
                CreateDbContext);
        }
        finally
        {
            ScrapeOrchestrator.CoverHttp = original;
        }

        Assert.Equal(1, result.Applied);
        Assert.False(reviewCalled);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("DC Comics", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Fact]
    public async Task Cover_hash_gate_fails_and_falls_through_to_interactive_review_when_covers_mismatch()
    {
        var issue = MakeIssue();
        Seed(issue);
        string localCoverPath = Path.Combine(_testRoot, "local-cover.png");
        File.WriteAllBytes(localCoverPath, TopLightBottomDarkCover());
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchWithImageJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings, getCoverPath: _ => localCoverPath);
        HttpClient original = ScrapeOrchestrator.CoverHttp;
        ScrapeOrchestrator.CoverHttp = new HttpClient(new FakeImageHttpMessageHandler(BottomLightTopDarkCover()));
        bool reviewCalled = false;

        ScrapeBatchResult result;
        try
        {
            result = await orchestrator.ScrapeAsync(
                new[] { issue }, isInteractive: true,
                (_, _, _, _, _) => { reviewCalled = true; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
                CreateDbContext);
        }
        finally
        {
            ScrapeOrchestrator.CoverHttp = original;
        }

        Assert.True(reviewCalled);
        Assert.Equal(0, result.Applied);
    }

    [Fact]
    public async Task Cover_hash_gate_fails_and_skips_silently_in_a_non_interactive_run()
    {
        var issue = MakeIssue();
        Seed(issue);
        string localCoverPath = Path.Combine(_testRoot, "local-cover.png");
        File.WriteAllBytes(localCoverPath, TopLightBottomDarkCover());
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchWithImageJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings, getCoverPath: _ => localCoverPath);
        HttpClient original = ScrapeOrchestrator.CoverHttp;
        ScrapeOrchestrator.CoverHttp = new HttpClient(new FakeImageHttpMessageHandler(BottomLightTopDarkCover()));

        ScrapeBatchResult result;
        try
        {
            result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: false, interactiveReview: null, CreateDbContext);
        }
        finally
        {
            ScrapeOrchestrator.CoverHttp = original;
        }

        Assert.Equal(0, result.Applied);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Null(context.Issues.Single(i => i.Id == 1).Publisher);
    }

    private const string TwoLookalikeVolumesJson =
        """
        {"status_code":1,"error":"OK","results":[
            {"id":1,"name":"Batman","start_year":"1990","publisher":{"name":"DC Comics"},"count_of_issues":50,"image":{"medium_url":"http://fake.test/series-a.png"}},
            {"id":2,"name":"Batman","start_year":"1990","publisher":{"name":"DC Comics"},"count_of_issues":6,"image":{"medium_url":"http://fake.test/series-b.png"}}]}
        """;

    private const string IssueWithOwnCoverJson =
        """
        {"status_code":1,"error":"OK","results":[{"id":555,"name":"The Beginning","issue_number":"3","image":{"medium_url":"http://fake.test/issue3.png"}},{"id":556,"name":"Next","issue_number":"4","image":{"medium_url":"http://fake.test/issue4.png"}}]}
        """;

    private async Task<(ScrapeBatchResult Result, bool ReviewCalled)> RunGateScenario(string number, string[] responses, Func<string, byte[]> imageFor)
    {
        var issue = MakeIssue();
        issue.Number = number;
        Seed(issue);
        string localCoverPath = Path.Combine(_testRoot, "local-cover.png");
        File.WriteAllBytes(localCoverPath, TopLightBottomDarkCover());
        var orchestrator = new ScrapeOrchestrator(Cv(new FakeHttpMessageHandler(responses)), new ComicVineMatchMemory(CreateDbContext),
            new ScrapeSettings { AutoChooseTopMatch = true }, getCoverPath: _ => localCoverPath);
        HttpClient original = ScrapeOrchestrator.CoverHttp;
        ScrapeOrchestrator.CoverHttp = new HttpClient(new FakeImageHttpMessageHandler(imageFor));
        bool reviewCalled = false;
        try
        {
            var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true,
                (_, _, _, _, _) => { reviewCalled = true; return Task.FromResult<ComicVineVolumeSearchResult?>(null); }, CreateDbContext);
            return (result, reviewCalled);
        }
        finally
        {
            ScrapeOrchestrator.CoverHttp = original;
        }
    }

    [Fact]
    public async Task CoverGate_ComparesTheBooksOwnIssueCover_NotTheGenericSeriesArt()
    {
        var result = await RunGateScenario("3",
            [TwoLookalikeVolumesJson, IssueWithOwnCoverJson, IssueDetailsJson],
            url => url.Contains("issue3") ? TopLightBottomDarkCover() : BottomLightTopDarkCover());

        Assert.False(result.ReviewCalled);
        Assert.Equal(1, result.Result.Applied);
    }

    [Fact]
    public async Task CoverGate_TpbGuard_BlocksIssueOne_WhenTheTopTwoSeriesHaveLookalikeArt()
    {
        var result = await RunGateScenario("1",
            [TwoLookalikeVolumesJson, TwoLookalikeVolumesJson],
            _ => TopLightBottomDarkCover());

        Assert.True(result.ReviewCalled);
        Assert.Equal(0, result.Result.Applied);
    }

    [Fact]
    public async Task CoverGate_TpbGuard_DoesNotApplyToOtherIssueNumbers()
    {
        var result = await RunGateScenario("3",
            [TwoLookalikeVolumesJson, IssueWithOwnCoverJson, IssueDetailsJson],
            _ => TopLightBottomDarkCover());

        Assert.False(result.ReviewCalled);
        Assert.Equal(1, result.Result.Applied);
    }

    [Fact]
    public async Task BatchResult_NormalApply_LandsOnlyInApplied()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal((1, 0, 0, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task Outcomes_NormalApply_RecordsTheMatchedSeriesNameAsTheReason()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        var outcome = Assert.Single(result.Outcomes);
        Assert.Equal(1, outcome.IssueId);
        Assert.Equal("Batman #3", outcome.BookLabel);
        Assert.Equal(ScrapeOutcomeKind.Applied, outcome.Kind);
        Assert.Equal("Matched \"Batman\"", outcome.Reason);
    }

    [Fact]
    public async Task Outcomes_SearchThrows_RecordsTheRealExceptionMessage()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(ErrorJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        var outcome = Assert.Single(result.Outcomes);
        Assert.Equal(ScrapeOutcomeKind.Failed, outcome.Kind);
        Assert.False(string.IsNullOrWhiteSpace(outcome.Reason));
    }

    [Fact]
    public async Task Outcomes_PermanentSkip_ReasonDistinguishesFromAPlainSkip()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) =>
            {
                using var context = CreateDbContext();
                context.Issues.Single(i => i.Id == issue.Id).ScrapePermanentlySkipped = true;
                context.SaveChanges();
                return Task.FromResult<ComicVineVolumeSearchResult?>(null);
            },
            CreateDbContext);

        var outcome = Assert.Single(result.Outcomes);
        Assert.Equal(ScrapeOutcomeKind.SkippedByUser, outcome.Kind);
        Assert.Equal("Skipped permanently", outcome.Reason);
    }

    [Fact]
    public async Task Outcomes_PlainSkip_ReasonIsJustSkipped()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext);

        var outcome = Assert.Single(result.Outcomes);
        Assert.Equal(ScrapeOutcomeKind.SkippedByUser, outcome.Kind);
        Assert.Equal("Skipped", outcome.Reason);
    }

    [Fact]
    public async Task BatchResult_UserSkip_LandsOnlyInSkippedByUser()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = false };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext);

        Assert.Equal((0, 1, 0, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task BatchResult_EmptySearch_LandsOnlyInNoMatchFound()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal((0, 0, 1, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task BatchResult_SearchThrows_LandsOnlyInFailed_NotNoMatchFound()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(ErrorJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal((0, 0, 0, 1), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task EmptySearch_WithAutoChooseOn_FallsThroughToInteractiveReview_WhenTheUserPicksAMatch()
    {
        var issue = MakeIssue();
        Seed(issue);
        var picked = new ComicVineVolumeSearchResult(1, "Batman", "1990", "DC Comics", 50, null);
        var comicVine = Cv(new FakeHttpMessageHandler(EmptyIssueSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        bool reviewCalled = false;

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, candidates, _, _) =>
            {
                reviewCalled = true;
                Assert.Empty(candidates);
                return Task.FromResult<ComicVineVolumeSearchResult?>(picked);
            },
            CreateDbContext);

        Assert.True(reviewCalled);
        Assert.Equal((1, 0, 0, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Equal("DC Comics", context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Fact]
    public async Task EmptySearch_WithAutoChooseOn_FallsThroughToInteractiveReview_WhenTheUserDeclines()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);
        bool reviewCalled = false;

        var result = await orchestrator.ScrapeAsync(
            new[] { issue }, isInteractive: true,
            (_, _, _, _, _) => { reviewCalled = true; return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.True(reviewCalled);
        Assert.Equal((0, 1, 0, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task EmptySearch_WithAutoChooseOn_NonInteractive_StillJustSkips_NoDialogEverAttempted()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: false, interactiveReview: null, CreateDbContext);

        Assert.Equal((0, 0, 1, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task TwoPhaseAutoChoose_DefersUnmatchedBooksToTheEnd_InsteadOfInterruptingTheBatch()
    {
        var series = new Series { Id = 1, Name = "Batman" };
        var bookA = new Issue { Id = 1, SeriesId = 1, Series = series, Number = "1", FilePath = "a.cbz" };
        var bookB = new Issue { Id = 2, SeriesId = 1, Number = "2", FilePath = "b.cbz" };
        var bookC = new Issue { Id = 3, SeriesId = 1, Number = "3", FilePath = "c.cbz" };
        Seed(bookA);
        using (var context = CreateDbContext())
        {
            context.Issues.Add(bookB);
            context.Issues.Add(bookC);
            context.SaveChanges();
        }

        bookB.Series = series;
        bookC.Series = series;

        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, EmptyIssueSearchJson,
            EmptyIssueSearchJson,
            VolumeSearchJson, EmptyIssueSearchJson,
            EmptyIssueSearchJson));

        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var reviewedLabels = new List<string>();
        var result = await orchestrator.ScrapeAsync(
            new[] { bookA, bookB, bookC }, isInteractive: true,
            (label, query, candidates, search, ct) => { reviewedLabels.Add(label); return Task.FromResult<ComicVineVolumeSearchResult?>(null); },
            CreateDbContext);

        Assert.Equal(new[] { "Batman #2" }, reviewedLabels);

        Assert.Equal(
            new[] { (1, ScrapeOutcomeKind.Applied), (3, ScrapeOutcomeKind.Applied), (2, ScrapeOutcomeKind.SkippedByUser) },
            result.Outcomes.Select(o => (o.IssueId, o.Kind)).ToArray());
    }

    [Fact]
    public async Task TwoPhaseAutoChoose_ReportsProgress_AutoMatchingThenSeparatelyReviewing()
    {
        var series = new Series { Id = 1, Name = "Batman" };
        var bookA = new Issue { Id = 1, SeriesId = 1, Series = series, Number = "1", FilePath = "a.cbz" };
        var bookB = new Issue { Id = 2, SeriesId = 1, Number = "2", FilePath = "b.cbz" };
        Seed(bookA);
        using (var context = CreateDbContext())
        {
            context.Issues.Add(bookB);
            context.SaveChanges();
        }

        bookB.Series = series;

        var comicVine = Cv(new FakeHttpMessageHandler(
            VolumeSearchJson, EmptyIssueSearchJson,
            EmptyIssueSearchJson,
            EmptyIssueSearchJson));

        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var progress = new List<(ScrapePhase Phase, int Total, int Index, int IssueId)>();
        await orchestrator.ScrapeAsync(
            new[] { bookA, bookB }, isInteractive: true,
            (_, _, _, _, _) => Task.FromResult<ComicVineVolumeSearchResult?>(null),
            CreateDbContext,
            onProgress: (phase, total, index, issue, bookLabel) => progress.Add((phase, total, index, issue.Id)));

        Assert.Equal(new[]
        {
            (ScrapePhase.AutoMatching, 2, 1, 1),
            (ScrapePhase.AutoMatching, 2, 2, 2),
            (ScrapePhase.Reviewing, 1, 1, 2),
        }, progress);
    }

    [Fact]
    public async Task TwoPhaseAutoChoose_NeverDefers_WhenNothingWouldCatchItLater()
    {
        var issue = MakeIssue();
        Seed(issue);
        var comicVine = Cv(new FakeHttpMessageHandler(EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, interactiveReview: null, CreateDbContext);

        Assert.Equal((0, 0, 1, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
    }

    [Fact]
    public async Task PermanentlySkippedIssue_IsExcludedEntirely_NoSearchEverAttempted()
    {
        var issue = MakeIssue();
        issue.ScrapePermanentlySkipped = true;
        Seed(issue);
        var handler = new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson);
        var comicVine = Cv(handler);
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { issue }, isInteractive: true, null, CreateDbContext);

        Assert.Equal((0, 0, 1, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
        Assert.Empty(handler.RequestedUrls);
        using PaperbunkrDbContext context = CreateDbContext();
        Assert.Null(context.Issues.Single(i => i.Id == 1).Publisher);
    }

    [Fact]
    public async Task PermanentlySkippedIssue_DoesNotBlockOtherBooksInTheSameBatch()
    {
        var series = new Series { Id = 1, Name = "Batman" };
        var skipped = new Issue { Id = 1, SeriesId = 1, Series = series, Number = "3", FilePath = "book.cbz", ScrapePermanentlySkipped = true };
        var normal = new Issue { Id = 2, SeriesId = 1, Series = series, Number = "4", FilePath = "book2.cbz" };
        using (PaperbunkrDbContext context = CreateDbContext())
        {
            context.Series.Add(series);
            context.Issues.AddRange(skipped, normal);
            context.SaveChanges();
        }

        var comicVine = Cv(new FakeHttpMessageHandler(VolumeSearchJson, EmptyIssueSearchJson));
        var matchMemory = new ComicVineMatchMemory(CreateDbContext);
        var settings = new ScrapeSettings { AutoChooseTopMatch = true };
        var orchestrator = new ScrapeOrchestrator(comicVine, matchMemory, settings);

        var result = await orchestrator.ScrapeAsync(new[] { skipped, normal }, isInteractive: true, null, CreateDbContext);

        Assert.Equal((1, 0, 1, 0), (result.Applied, result.SkippedByUser, result.NoMatchFound, result.Failed));
        using PaperbunkrDbContext context2 = CreateDbContext();
        Assert.Null(context2.Issues.Single(i => i.Id == 1).Publisher);
        Assert.Equal("DC Comics", context2.Issues.Single(i => i.Id == 2).Publisher);
    }
}
