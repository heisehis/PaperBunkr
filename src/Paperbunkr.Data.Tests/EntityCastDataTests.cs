using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class EntityCastDataTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public EntityCastDataTests()
    {
        _connection.Open();
        using var context = Context();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Night Courier", ContentType = ContentType.Comic };
        context.Issues.AddRange(
            new Issue { Series = series, Number = "1", Year = 2019, PageCount = 20, LastPageRead = 19, Characters = "Jun, Dispatch", MainCharacterOrTeam = "Jun", FilePath = "C:\\f\\1.cbz" },
            new Issue { Series = series, Number = "2", Year = 2019, PageCount = 20, Characters = "Jun Takeda", FilePath = "C:\\f\\2.cbz" },
            new Issue { Series = series, Number = "3", Year = 2020, PageCount = 20, Characters = "Dispatch", FilePath = "C:\\f\\3.cbz" });
        context.SaveChanges();
        EntityIndexSync.RebuildAll(context);
    }

    private PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite(_connection).Options);

    private static int Character(PaperbunkrDbContext context, string name) => context.Characters.Single(c => c.Name == name).Id;

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Merge_MovesAppearances_AndSurvivesARebuild()
    {
        using var context = Context();
        int target = Character(context, "Jun"), source = Character(context, "Jun Takeda");

        Assert.True(EntityIdentity.Merge(context, ComicMetadataEntityKind.Character, source, target));

        using (var after = Context())
        {
            EntityIndexSync.RebuildAll(after);
            Assert.False(after.Characters.Any(c => c.Name == "Jun Takeda"));
            Assert.Equal(2, after.CharacterAppearances.Count(a => a.CharacterId == target));
            Assert.Equal("Jun Takeda", after.Issues.Single(i => i.Number == "2").Characters);
            Assert.Equal(target, EntityNameLookup.Find(after, ComicMetadataEntityKind.Character, "jun takeda"));
        }
    }

    [Fact]
    public void Unmerge_GivesTheOldNameItsOwnEntryAgain()
    {
        using var context = Context();
        int target = Character(context, "Jun"), source = Character(context, "Jun Takeda");
        EntityIdentity.Merge(context, ComicMetadataEntityKind.Character, source, target);

        using var after = Context();
        Assert.True(EntityIdentity.Unmerge(after, ComicMetadataEntityKind.Character, target, "Jun Takeda"));

        Assert.Equal(1, after.CharacterAppearances.Count(a => a.CharacterId == target));
        Assert.True(after.Characters.Any(c => c.Name == "Jun Takeda"));
    }

    [Fact]
    public void Rename_KeepsTheLinks_AndRefusesATakenName()
    {
        using var context = Context();
        int jun = Character(context, "Jun");

        Assert.False(EntityIdentity.Rename(context, ComicMetadataEntityKind.Character, jun, "Dispatch"));
        Assert.True(EntityIdentity.Rename(context, ComicMetadataEntityKind.Character, jun, "The Night Courier"));
        EntityIndexSync.RebuildAll(context);

        Assert.Equal("The Night Courier", context.Characters.AsNoTracking().Single(c => c.Id == jun).Name);
        Assert.Equal(1, context.CharacterAppearances.Count(a => a.CharacterId == jun));
        Assert.False(context.Characters.Any(c => c.Name == "Jun"));
    }

    [Fact]
    public void PinnedEntries_AreNotPrunedWhenTheirLastIssueGoes()
    {
        using var context = Context();
        int jun = Character(context, "Jun"), other = Character(context, "Jun Takeda");
        EntityIdentity.SetPinned(context, ComicMetadataEntityKind.Character, jun, true);
        foreach (var issue in context.Issues.ToList()) issue.Characters = null;
        context.SaveChanges();

        EntityIndexSync.RebuildAll(context);

        Assert.True(context.Characters.Any(c => c.Id == jun));
        Assert.False(context.Characters.Any(c => c.Id == other));
    }

    [Fact]
    public void Appearances_SayWhereTheCharacterStars()
    {
        using var context = Context();
        var page = EntityPageResolver.Build(context, ComicMetadataEntityKind.Character, Character(context, "Jun"));
        Assert.True(Assert.Single(page.Appearances).IsStarring);
    }

    private EntityCatalogIssue Row(PaperbunkrDbContext context, int issueId, string number)
    {
        var row = new EntityCatalogIssue
        {
            Kind = ComicMetadataEntityKind.Character, EntityId = Character(context, "Jun"), Provider = ComicProvider.Metron,
            ExternalIssueId = issueId, ExternalSeriesId = 900, SeriesName = "Night Courier", Number = number, CoverDate = new DateTime(2019, 1, 1),
        };
        context.EntityCatalogIssues.Add(row);
        context.SaveChanges();
        return row;
    }

    [Fact]
    public void Catalog_KnowsWhatIsOnTheShelf_AndWantAddsAnUnfollowedSeries()
    {
        using var context = Context();
        Row(context, 1, "2");
        var gone = Row(context, 2, "9");
        int jun = Character(context, "Jun");

        var entries = EntityCatalog.Load(context, ComicMetadataEntityKind.Character, jun);
        Assert.Equal(new[] { true, false }, entries.OrderBy(e => e.Issue.ExternalIssueId).Select(e => e.IsOwned));

        Assert.True(EntityCatalog.Want(context, gone));
        var watched = Assert.Single(context.WatchedSeries);
        Assert.False(watched.WatchFutureReleases);
        Assert.True(EntityCatalog.Load(context, ComicMetadataEntityKind.Character, jun).Single(e => e.Issue.ExternalIssueId == 2).IsWanted);

        Assert.True(EntityCatalog.Unwant(context, gone));
        Assert.Empty(context.WantedIssues);
    }

    private sealed class Source(params CatalogPage[] pages) : IEntityCatalogSource
    {
        public int Calls;

        public Task<CatalogPage> GetEntityIssuesAsync(ComicMetadataEntityKind kind, string externalId, string? page, CancellationToken cancellationToken) =>
            Task.FromResult(pages[Calls++ % pages.Length]);
    }

    [Fact]
    public async Task Catalog_ReadsEveryPage_AndThenKeepsItForAWeek()
    {
        int jun;
        using (var context = Context())
        {
            jun = Character(context, "Jun");
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Character, EntityId = jun, Provider = ComicProvider.Metron, ExternalId = "7" });
            context.SaveChanges();
        }

        CatalogItem Item(int id) => new(id, 900, "Night Courier", 2019, id.ToString(), null, null, null);
        var source = new Source(new CatalogPage(new[] { Item(1) }, 2, "next"), new CatalogPage(new[] { Item(2) }, 2, null));
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var catalog = new EntityCatalog(Context, (_, _) => source, () => now);

        Assert.Equal(EntityCatalogOutcome.Loaded, await catalog.RefreshAsync(ComicMetadataEntityKind.Character, jun, false, null, default));
        Assert.Equal(EntityCatalogOutcome.Fresh, await catalog.RefreshAsync(ComicMetadataEntityKind.Character, jun, false, null, default));
        now = now.AddDays(8);
        Assert.Equal(EntityCatalogOutcome.Loaded, await catalog.RefreshAsync(ComicMetadataEntityKind.Character, jun, false, null, default));

        using var after = Context();
        Assert.Equal(2, after.EntityCatalogIssues.Count());
        Assert.Equal(4, source.Calls);
    }

    [Fact]
    public void MetronProfile_KeepsCreatorsAndTeams()
    {
        var profile = EntityProfileParser.FromMetron(JsonNode.Parse("""
            {"name":"Jun","desc":"Courier.","creators":[{"id":1,"name":"Mara"}],"teams":[{"id":2,"name":"Night Route"}],"resource_url":"https://metron.cloud/character/jun/"}
            """));

        Assert.Equal(new[] { (EntityFactKind.Creator, "Mara"), (EntityFactKind.Team, "Night Route"), (EntityFactKind.Link, "https://metron.cloud/character/jun/"), (EntityFactKind.Description, "Courier.") },
            profile!.Facts!.Select(f => (f.Kind, f.Value)));
    }

    [Fact]
    public void ComicVineProfile_ReadsTheFactsACardNeeds()
    {
        var profile = EntityProfileParser.FromComicVine(JsonNode.Parse("""
            {"results":{"name":"Jun","real_name":"Jun Takeda","powers":[{"id":41,"name":"Route sense"}],"character_enemies":[{"id":42,"name":"The Tollman"}],
             "first_appeared_in_issue":{"name":"Cold Start","issue_number":"1"}}}
            """));

        Assert.Equal(new[] { (EntityFactKind.RealName, "Jun Takeda"), (EntityFactKind.Power, "Route sense"), (EntityFactKind.Enemy, "The Tollman") },
            profile!.Facts!.Select(f => (f.Kind, f.Value)));
        Assert.All(profile.Facts!.Where(fact => fact.Kind is EntityFactKind.Power or EntityFactKind.Enemy), fact => Assert.Null(fact.Detail));
    }

    [Fact]
    public void ComicVineDebut_NamesTheSeriesAndDate_NotTheStory()
    {
        var profile = EntityProfileParser.FromComicVine(JsonNode.Parse("""{"results":{"first_appeared_in_issue":{"id":105342,"name":"Spider-Man!; The Bell Ringer","issue_number":"15"}}}"""));
        var debut = EntityProfileParser.DebutFromComicVine(JsonNode.Parse("""{"results":{"volume":{"name":"Amazing Fantasy"},"cover_date":"1962-08-31","issue_number":"15"}}"""));

        Assert.Equal(105342, profile!.FirstIssueId);
        Assert.Equal(("Amazing Fantasy #15", "1962-08-31"), (debut!.Value, debut.Detail));
    }

    [Fact]
    public void MetronProfile_CarriesTheComicVineId()
    {
        Assert.Equal(11202, EntityProfileParser.FromMetron(JsonNode.Parse("""{"name":"Hal Jordan","cv_id":11202}"""))!.ComicVineId);
    }

    [Fact]
    public void MetronIssueList_ReadsSeriesNumberAndTotal()
    {
        var page = EntityProfileParser.CatalogFromMetron(JsonNode.Parse("""
            {"count":42,"next":"https://metron.cloud/api/character/7/issue_list/?page=2","results":[
              {"id":5,"number":"3","cover_date":"2019-03-01","image":"https://x/y.jpg","series":{"id":900,"name":"Night Courier","year_began":2019}}]}
            """));

        Assert.Equal(42, page.Total);
        var item = Assert.Single(page.Items);
        Assert.Equal((5, 900, "Night Courier", "3", 2019), (item.IssueId, item.SeriesId!.Value, item.SeriesName, item.Number, item.CoverDate!.Value.Year));
    }

    [Fact]
    public void FetchedFacts_DoNotOverwriteAnEditedRealName()
    {
        using var context = Context();
        int jun = Character(context, "Jun");
        EntityFactStore.SetRealName(context, ComicMetadataEntityKind.Character, jun, "Mine");
        EntityIdentity.State(context, ComicMetadataEntityKind.Character, jun).Edited |= EntityEditedFields.RealName;
        context.SaveChanges();

        EntityFactStore.Save(context, ComicMetadataEntityKind.Character, jun, new[] { new ProfileFact(EntityFactKind.RealName, "Theirs"), new ProfileFact(EntityFactKind.Power, "Sight") });
        context.SaveChanges();

        Assert.Equal(new[] { "Mine", "Sight" }, EntityFactStore.Load(context, ComicMetadataEntityKind.Character, jun).Select(f => f.Value));
    }

    [Fact]
    public void ReviewedVerseDbFacts_LockTheChosenProviderSetAcrossRefreshes()
    {
        using var context = Context();
        int jun = Character(context, "Jun");
        EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, jun, ComicProvider.ComicVine,
            new[] { new ProfileFact(EntityFactKind.Power, "Weather control") });
        EntityFactStore.ApplyReviewedVerseDbFacts(context, ComicMetadataEntityKind.Character, jun,
            new[] { new ProfileFact(EntityFactKind.Power, "Route sense") });
        context.SaveChanges();

        Assert.False(EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, jun, ComicProvider.ComicVine,
            new[] { new ProfileFact(EntityFactKind.Power, "Updated ComicVine power") }));
        context.SaveChanges();

        var powers = EntityFactStore.Load(context, ComicMetadataEntityKind.Character, jun)
            .Where(fact => fact.FactKind == EntityFactKind.Power).ToList();
        Assert.Contains(powers, fact => fact.SourceProvider == ComicProvider.ComicVine && fact.Value == "Weather control");
        Assert.Contains(powers, fact => fact.SourceProvider == ComicProvider.VerseDB && fact.Value == "Route sense" && fact.IsUserEdited);
    }
}
