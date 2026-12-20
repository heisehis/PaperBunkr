using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tests;

public sealed class EntityProfilePersistenceTests
{
    [Fact]
    public void ExistingEntityProfilesRemainPersistableAndNoStoreOverridesPersistence()
    {
        var legacyProfile = new EntityProfile(null, null, Array.Empty<string>());
        Assert.True(legacyProfile.EffectiveCachePolicy.ShouldPersist);
        Assert.False(legacyProfile.EffectiveCachePolicy.NoStore);

        var noStoreProfile = legacyProfile with
        {
            CachePolicy = new EntityProfileCachePolicy(NoStore: true),
        };
        Assert.False(noStoreProfile.EffectiveCachePolicy.ShouldPersist);
    }

    [Fact]
    public void MigrationBackfillsKnownProvidersAndResolvesDuplicatePositions()
    {
        const string migrationId = "20261216120000_AddEntityProfileProvenanceAndRelationships";
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite(connection)
            .Options;
        using var context = new PaperbunkrDbContext(options);
        context.Database.ExecuteSqlRaw("CREATE TABLE EntityFacts (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Kind INTEGER NOT NULL, EntityId INTEGER NOT NULL, FactKind INTEGER NOT NULL, Position INTEGER NOT NULL, Value TEXT NOT NULL, Detail TEXT NULL, IsUserEdited INTEGER NOT NULL DEFAULT 0, SourceProvider INTEGER NULL);");
        context.Database.ExecuteSqlRaw("INSERT INTO EntityFacts (Kind, EntityId, FactKind, Position, Value, IsUserEdited, SourceProvider) VALUES (0, 7, 26, 4, 'metron-a', 0, 1), (0, 7, 26, 4, 'metron-b', 0, 1), (0, 7, 26, 4, 'legacy-user', 1, NULL), (0, 7, 26, 4, 'legacy-other', 0, NULL);");
        context.Database.ExecuteSqlRaw("CREATE TABLE __EFMigrationsHistory (MigrationId TEXT NOT NULL PRIMARY KEY, ProductVersion TEXT NOT NULL);");
        foreach (string previousMigration in context.Database.GetMigrations().Where(id => string.CompareOrdinal(id, migrationId) < 0))
            context.Database.ExecuteSqlRaw("INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ({0}, {1});", previousMigration, "10.0.11");

        context.Database.Migrate(migrationId);

        var facts = new List<(int Position, int SourceKind, int? SourceProvider, bool IsUserEdited, string Value)>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Position, SourceKind, SourceProvider, IsUserEdited, Value FROM EntityFacts ORDER BY SourceKind, Position";
        using var reader = command.ExecuteReader();
        while (reader.Read())
            facts.Add((reader.GetInt32(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.GetInt32(3) != 0, reader.GetString(4)));

        Assert.Equal(4, facts.Count);
        Assert.Equal(new[] { 0, 1 }, facts.Where(fact => fact.SourceKind == (int)EntityFactSourceKind.ExistingLegacy)
            .Select(fact => fact.Position));
        Assert.All(facts.Where(fact => fact.SourceKind == (int)EntityFactSourceKind.ExistingLegacy),
            fact => Assert.Null(fact.SourceProvider));
        Assert.Contains(facts, fact => fact.Value == "legacy-user" && fact.IsUserEdited);
        Assert.Equal(new[] { 0, 1 }, facts.Where(fact => fact.SourceKind == (int)EntityFactSourceKind.Provider)
            .Select(fact => fact.Position));
        Assert.All(facts.Where(fact => fact.SourceKind == (int)EntityFactSourceKind.Provider),
            fact => Assert.Equal((int)ComicProvider.Metron, fact.SourceProvider));
    }

    [Fact]
    public void ProviderFactReplacementPreservesOtherProvidersAndUserLocks()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = CreateContext(connection);

        Assert.True(EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, 12,
            ComicProvider.Metron, new[] { new ProfileFact(EntityFactKind.Alias, "Ororo") }));
        Assert.True(EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, 12,
            ComicProvider.ComicVine, new[] { new ProfileFact(EntityFactKind.Alias, "Storm") }));
        context.SaveChanges();

        Assert.True(EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, 12,
            ComicProvider.Metron, new[] { new ProfileFact(EntityFactKind.Alias, "Weather Witch") }));
        Assert.True(EntityFactStore.ReplaceUserFacts(context, ComicMetadataEntityKind.Character, 12,
            new[] { new ProfileFact(EntityFactKind.RealName, "User Value") }));
        context.SaveChanges();

        Assert.False(EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, 12,
            ComicProvider.VerseDB, new[] { new ProfileFact(EntityFactKind.RealName, "Provider Value") }));

        var aliases = EntityFactStore.Load(context, ComicMetadataEntityKind.Character, 12)
            .Where(fact => fact.FactKind == EntityFactKind.Alias)
            .ToList();
        Assert.Equal(2, aliases.Count);
        Assert.Contains(aliases, fact => fact.Value == "Weather Witch" && fact.SourceProvider == ComicProvider.Metron);
        Assert.Contains(aliases, fact => fact.Value == "Storm" && fact.SourceProvider == ComicProvider.ComicVine);

        var realName = Assert.Single(EntityFactStore.Load(context, ComicMetadataEntityKind.Character, 12)
            .Where(fact => fact.FactKind == EntityFactKind.RealName));
        Assert.Equal(EntityFactSourceKind.User, realName.SourceKind);
        Assert.Null(realName.SourceProvider);
        Assert.True(realName.IsUserEdited);
    }

    [Fact]
    public void ReviewedFactsRespectDescriptionAndAliasPageLocks()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = CreateContext(connection);
        context.EntityPageStates.Add(new EntityPageState
        {
            Kind = ComicMetadataEntityKind.Character,
            EntityId = 21,
            Edited = EntityEditedFields.Description | EntityEditedFields.Aliases,
        });
        context.SaveChanges();

        Assert.False(EntityFactStore.ApplyReviewedVerseDbFacts(context, ComicMetadataEntityKind.Character, 21,
            new[]
            {
                new ProfileFact(EntityFactKind.Description, "Provider description"),
                new ProfileFact(EntityFactKind.Alias, "Provider alias"),
            }));

        Assert.Empty(EntityFactStore.Load(context, ComicMetadataEntityKind.Character, 21));
    }

    [Fact]
    public void ProviderFactsRetainLocalizedNamesAndFactualCounts()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = CreateContext(connection);

        Assert.True(EntityFactStore.ReplaceProviderFacts(context, ComicMetadataEntityKind.Character, 38,
            ComicProvider.VerseDB, new[]
            {
                new ProfileFact(EntityFactKind.LocalizedName, "La Tornade", LanguageCode: "fr", IsOriginalLanguage: true),
                new ProfileFact(EntityFactKind.AppearanceCount, "14", Count: 14),
            }));
        context.SaveChanges();

        var facts = EntityFactStore.Load(context, ComicMetadataEntityKind.Character, 38);
        var localizedName = Assert.Single(facts.Where(fact => fact.FactKind == EntityFactKind.LocalizedName));
        Assert.Equal("fr", localizedName.LanguageCode);
        Assert.True(localizedName.IsOriginalLanguage);
        var count = Assert.Single(facts.Where(fact => fact.FactKind == EntityFactKind.AppearanceCount));
        Assert.Equal(14, count.Count);
    }

    [Fact]
    public void RelationshipPagesPromoteInOrderAndFailedRefreshKeepsCompleteGeneration()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = CreateContext(connection);
        var fetchedAt = DateTimeOffset.UtcNow;

        int firstGeneration = Assert.IsType<int>(EntityRelatedListStore.AppendPage(context,
            ComicMetadataEntityKind.Character, 5, ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5",
            Page(1, null, "cursor-2", fetchedAt,
                Item("team-1", 0, "Alpha"), Item("team-2", 1, "Beta"))));
        context.SaveChanges();
        Assert.Equal(firstGeneration, EntityRelatedListStore.AppendPage(context,
            ComicMetadataEntityKind.Character, 5, ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5",
            Page(2, "cursor-2", null, fetchedAt.AddMinutes(1), Item("team-3", 0, "Gamma")), firstGeneration));
        context.SaveChanges();

        Assert.True(EntityRelatedListStore.PromoteCompleteRefresh(context, ComicMetadataEntityKind.Character, 5,
            ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5", firstGeneration));
        context.SaveChanges();

        int pendingGeneration = Assert.IsType<int>(EntityRelatedListStore.AppendPage(context,
            ComicMetadataEntityKind.Character, 5, ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5",
            Page(1, null, "cursor-new", fetchedAt.AddHours(1), Item("team-new", 0, "New"))));
        context.SaveChanges();

        var duringRefresh = EntityRelatedListStore.Load(context, ComicMetadataEntityKind.Character, 5,
            ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5");
        Assert.NotNull(duringRefresh);
        Assert.Equal(firstGeneration, duringRefresh.CurrentGeneration);
        Assert.Equal(pendingGeneration, duringRefresh.PendingGeneration);
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, duringRefresh.Items.Select(item => item.Name));

        Assert.True(EntityRelatedListStore.FailRefresh(context, ComicMetadataEntityKind.Character, 5,
            ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5", pendingGeneration, "network failure", fetchedAt.AddHours(1)));
        context.SaveChanges();

        var afterFailure = EntityRelatedListStore.Load(context, ComicMetadataEntityKind.Character, 5,
            ComicProvider.VerseDB, EntityRelationKind.Teams, "char-5");
        Assert.NotNull(afterFailure);
        Assert.Equal(EntityRelatedListStatus.Failed, afterFailure.Status);
        Assert.True(afterFailure.IsComplete);
        Assert.Null(afterFailure.PendingGeneration);
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, afterFailure.Items.Select(item => item.Name));
    }

    [Fact]
    public void NoStorePageDoesNotCreatePersistentListOrGeneration()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var context = CreateContext(connection);
        var page = Page(1, null, null, DateTimeOffset.UtcNow, Item("team-1", 0, "Alpha"));
        page.NoStore = true;

        Assert.Null(EntityRelatedListStore.AppendPage(context, ComicMetadataEntityKind.Character, 9,
            ComicProvider.VerseDB, EntityRelationKind.Teams, "char-9", page));
        context.SaveChanges();

        Assert.Null(EntityRelatedListStore.Load(context, ComicMetadataEntityKind.Character, 9,
            ComicProvider.VerseDB, EntityRelationKind.Teams, "char-9"));
        Assert.Empty(context.EntityRelatedPages);
        Assert.Empty(context.EntityRelatedItems);
    }

    private static PaperbunkrDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite(connection)
            .Options;
        var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private static EntityRelatedPage Page(int number, string? requestPage, string? nextPage,
        DateTimeOffset fetchedAt, params EntityRelatedItem[] items) => new()
    {
        PageNumber = number,
        RequestPage = requestPage,
        NextPage = nextPage,
        Total = 3,
        ETag = $"etag-{number}",
        FetchedAt = fetchedAt,
        FreshUntil = fetchedAt.AddHours(1),
        ExpiresAt = fetchedAt.AddHours(2),
        Items = items,
    };

    private static EntityRelatedItem Item(string externalId, int position, string name) => new()
    {
        ExternalId = externalId,
        RelatedEntityKind = ComicMetadataEntityKind.Team,
        Position = position,
        Name = name,
    };
}
