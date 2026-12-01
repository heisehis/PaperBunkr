using cYo.Projects.ComicRack.Engine;
using cYo.Projects.ComicRack.Engine.Database;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class CeLibraryMigratorTests : IDisposable
{
    private readonly string _xmlPath;
    private readonly string _dbPath;

    public CeLibraryMigratorTests()
    {
        _xmlPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_test_{Guid.NewGuid():N}.xml");
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_test_{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        TryDelete(_xmlPath);
        TryDelete(_xmlPath + ".bak");
        TryDelete(_dbPath);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
        }
    }

    private static ComicDatabase BuildSampleDatabase()
    {
        var db = ComicDatabase.CreateNew();

        db.Books.Add(new ComicBook
        {
            Series = "Astro Sentinels",
            Number = "1",
            Volume = 1,
            Writer = "Jane Doe",
            Publisher = "Bunker Comics",
            Genre = "Sci-Fi",
            Manga = MangaYesNo.No,
        });
        db.Books.Add(new ComicBook
        {
            Series = "Astro Sentinels",
            Number = "2",
            Volume = 1,
            Writer = "Jane Doe",
            Publisher = "Bunker Comics",
            Genre = "Sci-Fi",
            Manga = MangaYesNo.No,
        });

        db.Books.Add(new ComicBook
        {
            Series = "Moonlit Blade",
            Number = "1",
            Volume = 1,
            Writer = "Kenji Sato",
            Publisher = "Paper Press",
            Genre = "Action",
            Manga = MangaYesNo.YesAndRightToLeft,
            SeriesComplete = YesNo.Yes,
        });
        db.Books.Add(new ComicBook
        {
            Series = "Moonlit Blade",
            Number = "2",
            Volume = 1,
            Writer = "Kenji Sato",
            Publisher = "Paper Press",
            Genre = "Action",
            Manga = MangaYesNo.YesAndRightToLeft,
            SeriesComplete = YesNo.Yes,
        });
        db.Books.Add(new ComicBook
        {
            Series = "Moonlit Blade",
            Number = "3",
            Volume = 1,
            Writer = "Kenji Sato",
            Publisher = "Paper Press",
            Genre = "Action",
            Manga = MangaYesNo.YesAndRightToLeft,
            SeriesComplete = YesNo.Yes,
        });

        db.Books.Add(new ComicBook
        {
            Series = "Sunrise Diner",
            Number = "1",
            Writer = "Aiko Tanaka",
            Manga = MangaYesNo.Yes,
        });

        db.Books.Add(new ComicBook
        {
            Series = "Forgotten Reels",
            Number = "1",
            Manga = MangaYesNo.Unknown,
        });

        return db;
    }

    private static DbContextOptions<PaperbunkrDbContext> BuildContextOptions(string dbPath) =>
        new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

    [Fact]
    public void Migrate_WritesGroupedSeriesAndIssues_FromRealSerializedXml()
    {
        var source = BuildSampleDatabase();
        source.SaveXml(_xmlPath);
        Assert.True(File.Exists(_xmlPath));

        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        Assert.Equal(7, loaded.Books.Count);

        var options = BuildContextOptions(_dbPath);
        using (var context = new PaperbunkrDbContext(options))
        {
            context.Database.EnsureCreated();

            var migrator = new CeLibraryMigrator();
            var result = migrator.Migrate(loaded, context);

            Assert.Equal(4, result.SeriesCreated);
            Assert.Equal(7, result.IssuesCreated);
            Assert.Equal(1, result.SeriesWithGuessedContentType);
        }

        using (var context = new PaperbunkrDbContext(options))
        {
            Assert.Equal(4, context.Series.Count());
            Assert.Equal(7, context.Issues.Count());

            var astro = context.Series.Include(s => s.Issues).Single(s => s.Name == "Astro Sentinels");
            Assert.Equal(ContentType.Comic, astro.ContentType);
            Assert.Equal(ReadingMode.LeftToRight, astro.ReadingMode);
            Assert.Equal(2, astro.Issues.Count);
            Assert.False(astro.IsComplete);
            Assert.Equal(SeriesStatus.Unknown, astro.Status);
            Assert.All(astro.Issues, i => Assert.False(i.IsFinalIssue));

            var moonlit = context.Series.Include(s => s.Issues).Single(s => s.Name == "Moonlit Blade");
            Assert.Equal(ContentType.Manga, moonlit.ContentType);
            Assert.Equal(ReadingMode.RightToLeft, moonlit.ReadingMode);
            Assert.Equal(3, moonlit.Issues.Count);
            Assert.True(moonlit.IsComplete);
            Assert.Equal(SeriesStatus.Completed, moonlit.Status);
            Assert.All(moonlit.Issues, i => Assert.True(i.IsFinalIssue));

            var sunrise = context.Series.Single(s => s.Name == "Sunrise Diner");
            Assert.Equal(ContentType.Manga, sunrise.ContentType);
            Assert.Equal(ReadingMode.LeftToRight, sunrise.ReadingMode);

            var forgotten = context.Series.Single(s => s.Name == "Forgotten Reels");
            Assert.Equal(ContentType.Unknown, forgotten.ContentType);
            Assert.Equal(ReadingMode.LeftToRight, forgotten.ReadingMode);
        }
    }

    [Fact]
    public void Preview_ReportsCountsWithoutWritingToContext()
    {
        var source = BuildSampleDatabase();
        source.SaveXml(_xmlPath);

        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        var migrator = new CeLibraryMigrator();

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        var preview = migrator.Preview(loaded, context);

        Assert.Equal(4, preview.SeriesCount);
        Assert.Equal(7, preview.IssueCount);
        Assert.Equal(1, preview.SeriesWithGuessedContentType);
        Assert.Empty(context.Series);
    }

    [Fact]
    public void Migrate_FromCheckedInFixture_ProducesExpectedCounts()
    {
        string fixturePath = Path.Combine(AppContext.BaseDirectory, "TestData", "SampleComicDb.xml");
        Assert.True(File.Exists(fixturePath), $"Fixture not found at {fixturePath}");

        var loaded = CeLibraryMigrator.LoadFromXml(fixturePath);
        Assert.Equal(7, loaded.Books.Count);

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        var result = new CeLibraryMigrator().Migrate(loaded, context);

        Assert.Equal(4, result.SeriesCreated);
        Assert.Equal(7, result.IssuesCreated);
        Assert.Equal(1, result.SeriesWithGuessedContentType);
    }

    [Fact]
    public void ComicDbSmartLists_ArePreviewedAndCommittedWithLibraryMigration()
    {
        string fixturePath = Path.Combine(AppContext.BaseDirectory, "TestData", "SampleComicDb.xml");
        var loaded = CeLibraryMigrator.LoadFromXmlWithSmartLists(fixturePath);
        Assert.NotEmpty(loaded.SmartLists);

        using var context = new PaperbunkrDbContext(BuildContextOptions(_dbPath));
        context.Database.EnsureCreated();
        var migrator = new CeLibraryMigrator();
        var preview = migrator.Preview(loaded.Database, context, loaded.SmartLists);
        Assert.Equal(loaded.SmartLists.Count(d => !d.IsEmpty), preview.SmartLists!.Count(r => r.WillImport));

        var result = migrator.Migrate(loaded.Database, context, smartLists: loaded.SmartLists);

        Assert.Equal(result.SmartListsCreated, context.SmartLists.Count());
        Assert.Equal(loaded.SmartLists.Count(d => !d.IsEmpty), result.SmartListsCreated);
    }

    [Fact]
    public void Migrate_EmbeddedFileSeriesDisagreesWithCeCache_UsesEmbeddedName()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Warhammer 40", Number = "5", FilePath = @"C:\comics\will-of-iron-05.cbz" });

        var reader = (string path) => path == @"C:\comics\will-of-iron-05.cbz"
            ? new ComicInfo { Series = "Warhammer 40,000: Will of Iron", Number = "5" }
            : null;

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        new CeLibraryMigrator(reader).Migrate(db, context);

        var series = Assert.Single(context.Series);
        Assert.Equal("Warhammer 40,000: Will of Iron", series.Name);
    }

    [Fact]
    public void Migrate_EmbeddedFileNotReadable_FallsBackToCeCachedSeries()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Warhammer 40", Number = "5", FilePath = @"C:\comics\missing.cbz" });

        var reader = (string _) => (ComicInfo?)null;

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        new CeLibraryMigrator(reader).Migrate(db, context);

        var series = Assert.Single(context.Series);
        Assert.Equal("Warhammer 40", series.Name);
    }

    [Fact]
    public void Migrate_NoFilePath_FallsBackToCeCachedSeries_NoThrow()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Warhammer 40", Number = "5" });

        var reader = (string _) => (ComicInfo?)null;

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        new CeLibraryMigrator(reader).Migrate(db, context);

        var series = Assert.Single(context.Series);
        Assert.Equal("Warhammer 40", series.Name);
    }

    [Fact]
    public void Migrate_EmbeddedInfoAvailable_OverridesOtherFieldsToo_NotJustSeries()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook
        {
            Series = "Warhammer 40",
            Number = "5",
            Writer = "CE Cached Writer",
            FilePath = @"C:\comics\will-of-iron-05.cbz",
        });

        var reader = (string path) => path == @"C:\comics\will-of-iron-05.cbz"
            ? new ComicInfo { Series = "Warhammer 40,000: Will of Iron", Number = "5", Title = "Revelations Part 1", Writer = "Embedded Writer" }
            : null;

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        new CeLibraryMigrator(reader).Migrate(db, context);

        var issue = Assert.Single(context.Issues);
        Assert.Equal("Revelations Part 1", issue.Title);
        Assert.Equal("Embedded Writer", issue.Writer);
    }

    [Fact]
    public void Migrate_EmbeddedInfoBlankField_FallsBackToCeCachedValue_ForThatFieldOnly()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook
        {
            Series = "Warhammer 40",
            Number = "5",
            Writer = "CE Cached Writer",
            FilePath = @"C:\comics\will-of-iron-05.cbz",
        });

        var reader = (string path) => path == @"C:\comics\will-of-iron-05.cbz"
            ? new ComicInfo { Series = "Warhammer 40,000: Will of Iron", Number = "5" }
            : null;

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        new CeLibraryMigrator(reader).Migrate(db, context);

        var issue = Assert.Single(context.Issues);
        Assert.Equal("CE Cached Writer", issue.Writer);
    }

    [Fact]
    public void Preview_AndMigrate_AgreeOnSeriesCount_WhenEmbeddedDisagreesWithCache()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Warhammer 40", Number = "5", FilePath = @"C:\comics\will-of-iron-05.cbz" });
        db.Books.Add(new ComicBook { Series = "Warhammer 40", Number = "1", FilePath = @"C:\comics\fallen-01.cbz" });

        var reader = (string path) => path switch
        {
            @"C:\comics\will-of-iron-05.cbz" => new ComicInfo { Series = "Warhammer 40,000: Will of Iron", Number = "5" },
            @"C:\comics\fallen-01.cbz" => new ComicInfo { Series = "Warhammer 40,000: Fallen", Number = "1" },
            _ => null,
        };

        var options = BuildContextOptions(_dbPath);
        using var previewContext = new PaperbunkrDbContext(options);
        previewContext.Database.EnsureCreated();
        var preview = new CeLibraryMigrator(reader).Preview(db, previewContext);
        Assert.Equal(2, preview.SeriesCount);

        using var migrateContext = new PaperbunkrDbContext(options);
        new CeLibraryMigrator(reader).Migrate(db, migrateContext);
        Assert.Equal(2, migrateContext.Series.Count());
    }

    [Fact]
    public void Preview_AndMigrate_AgreeOnGuessedContentType_ForMixedMangaValuesWithinASeries()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Mixed Signals", Number = "1", Manga = MangaYesNo.Yes });
        db.Books.Add(new ComicBook { Series = "Mixed Signals", Number = "2", Manga = MangaYesNo.Unknown });
        db.SaveXml(_xmlPath);

        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        var migrator = new CeLibraryMigrator();

        var options = BuildContextOptions(_dbPath);
        using (var previewContext = new PaperbunkrDbContext(options))
        {
            previewContext.Database.EnsureCreated();
            var preview = migrator.Preview(loaded, previewContext);
            Assert.Equal(1, preview.SeriesWithGuessedContentType);
        }

        using var context = new PaperbunkrDbContext(options);
        var result = migrator.Migrate(loaded, context);

        Assert.Equal(1, result.SeriesWithGuessedContentType);
    }

    [Theory]
    [InlineData(MangaYesNo.YesAndRightToLeft, ContentType.Manga, ReadingMode.RightToLeft)]
    [InlineData(MangaYesNo.Yes, ContentType.Manga, ReadingMode.LeftToRight)]
    [InlineData(MangaYesNo.No, ContentType.Comic, ReadingMode.LeftToRight)]
    [InlineData(MangaYesNo.Unknown, ContentType.Unknown, ReadingMode.LeftToRight)]
    public void MapMangaField_MatchesDocsSection6Table(MangaYesNo manga, ContentType expectedContentType, ReadingMode expectedReadingMode)
    {
        var (contentType, readingMode) = CeLibraryMigrator.MapMangaField(manga);
        Assert.Equal(expectedContentType, contentType);
        Assert.Equal(expectedReadingMode, readingMode);
    }

    [Fact]
    public void Migrate_ReRun_IsIdempotentAndSyncsOnlyNewIssues()
    {
        var source = BuildSampleDatabase();
        source.SaveXml(_xmlPath);
        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);

        var options = BuildContextOptions(_dbPath);
        var migrator = new CeLibraryMigrator();

        using (var context = new PaperbunkrDbContext(options))
        {
            context.Database.EnsureCreated();
            migrator.Migrate(loaded, context);
        }

        string secondXmlPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_test_{Guid.NewGuid():N}.xml");
        try
        {
            var updated = BuildSampleDatabase();
            updated.Books.Add(new ComicBook
            {
                Series = "Astro Sentinels",
                Number = "3",
                Volume = 1,
                Writer = "Jane Doe",
                Publisher = "Bunker Comics",
                Genre = "Sci-Fi",
                Manga = MangaYesNo.No,
            });
            updated.SaveXml(secondXmlPath);
            var reloaded = CeLibraryMigrator.LoadFromXml(secondXmlPath);

            using var context = new PaperbunkrDbContext(options);
            var result = migrator.Migrate(reloaded, context);

            Assert.Equal(0, result.SeriesCreated);
            Assert.Equal(1, result.IssuesCreated);
            Assert.Equal(1, result.SeriesMerged);

            Assert.Equal(4, context.Series.Count());
            Assert.Equal(8, context.Issues.Count());

            var astro = context.Series.Include(s => s.Issues).Single(s => s.Name == "Astro Sentinels");
            Assert.Equal(3, astro.Issues.Count);
        }
        finally
        {
            if (File.Exists(secondXmlPath))
            {
                File.Delete(secondXmlPath);
            }
        }
    }

    [Fact]
    public void Preview_ReportsFuzzyConflictCandidate_ForNearDuplicateSeriesNames()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Silver City", Number = "1", Manga = MangaYesNo.No });
        db.Books.Add(new ComicBook { Series = "Silver Citi", Number = "1", Manga = MangaYesNo.No });
        db.SaveXml(_xmlPath);

        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        var migrator = new CeLibraryMigrator();

        var options = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(options);
        context.Database.EnsureCreated();

        var preview = migrator.Preview(loaded, context);

        Assert.Equal(2, preview.SeriesCount);
        var candidate = Assert.Single(preview.ConflictCandidates);
        Assert.True(candidate.Similarity >= SeriesNameMatcher.SimilarityThreshold);
    }

    [Fact]
    public void Migrate_WithMergeGroupsOption_CombinesConflictingSeriesIntoOne()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Silver City", Number = "1", Manga = MangaYesNo.No });
        db.Books.Add(new ComicBook { Series = "Silver Citi", Number = "1", Manga = MangaYesNo.No });
        db.SaveXml(_xmlPath);

        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        var migrator = new CeLibraryMigrator();

        var dbOptions = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(dbOptions);
        context.Database.EnsureCreated();

        var migrationOptions = new MigrationOptions
        {
            MergeGroups = new List<List<string>> { new() { "Silver City", "Silver Citi" } },
        };

        var result = migrator.Migrate(loaded, context, migrationOptions);

        Assert.Equal(1, result.SeriesCreated);
        Assert.Equal(2, result.IssuesCreated);
        Assert.Equal(0, result.ConflictsPending);
        Assert.Empty(context.SeriesConflicts);

        var series = Assert.Single(context.Series.Include(s => s.Issues));
        Assert.Equal("Silver City", series.Name);
        Assert.Equal(2, series.Issues.Count);
    }

    [Fact]
    public void Migrate_WithNoConflictDecision_WritesPendingSeriesConflict()
    {
        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Silver City", Number = "1", Manga = MangaYesNo.No });
        db.Books.Add(new ComicBook { Series = "Silver Citi", Number = "1", Manga = MangaYesNo.No });
        db.SaveXml(_xmlPath);

        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        var migrator = new CeLibraryMigrator();

        var dbOptions = BuildContextOptions(_dbPath);
        using var context = new PaperbunkrDbContext(dbOptions);
        context.Database.EnsureCreated();

        var result = migrator.Migrate(loaded, context);

        Assert.Equal(2, result.SeriesCreated);
        Assert.Equal(1, result.ConflictsPending);

        var conflict = Assert.Single(context.SeriesConflicts);
        Assert.Equal(SeriesConflictStatus.Pending, conflict.Status);
        Assert.Equal(2, context.Series.Count());
    }

    [Fact]
    public void Migrate_WithMergeIntoExistingOption_FoldsIncomingSeriesIntoTargetAndSkipsConflictRow()
    {
        var dbOptions = BuildContextOptions(_dbPath);

        int existingSeriesId;
        using (var context = new PaperbunkrDbContext(dbOptions))
        {
            context.Database.EnsureCreated();
            var existing = new Series { Name = "Silver City", SortName = "Silver City" };
            existing.Issues.Add(new Issue { Number = "1" });
            context.Series.Add(existing);
            context.SaveChanges();
            existingSeriesId = existing.Id;
        }

        var db = ComicDatabase.CreateNew();
        db.Books.Add(new ComicBook { Series = "Silver Citi", Number = "2", Manga = MangaYesNo.No });
        db.SaveXml(_xmlPath);
        var loaded = CeLibraryMigrator.LoadFromXml(_xmlPath);
        var migrator = new CeLibraryMigrator();

        using var migrateContext = new PaperbunkrDbContext(dbOptions);
        var migrationOptions = new MigrationOptions
        {
            MergeIntoExisting = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["Silver Citi"] = existingSeriesId,
            },
        };

        var result = migrator.Migrate(loaded, migrateContext, migrationOptions);

        Assert.Equal(0, result.SeriesCreated);
        Assert.Equal(1, result.SeriesMerged);
        Assert.Equal(1, result.IssuesCreated);
        Assert.Equal(0, result.ConflictsPending);
        Assert.Empty(migrateContext.SeriesConflicts);

        var series = Assert.Single(migrateContext.Series.Include(s => s.Issues));
        Assert.Equal(2, series.Issues.Count);
    }

    [Fact]
    public void MapStoryFields_OnlyIfBlank_PreservesExistingValues_FillsOnlyBlankOnes()
    {
        var info = new ComicInfo
        {
            Writer = "Incoming Writer",
            Publisher = "Incoming Publisher",
            Genre = "Incoming Genre",
        };
        var issue = new Issue
        {
            Writer = "Existing Writer",
            Publisher = null,
        };

        CeLibraryMigrator.MapStoryFields(info, issue, onlyIfBlank: true);

        Assert.Equal("Existing Writer", issue.Writer);
        Assert.Equal("Incoming Publisher", issue.Publisher);
        Assert.Equal("Incoming Genre", issue.JoinedGenre());
    }

    [Fact]
    public void MapStoryFields_DefaultBehavior_AlwaysOverwrites()
    {
        var info = new ComicInfo { Writer = "Incoming Writer" };
        var issue = new Issue { Writer = "Existing Writer" };

        CeLibraryMigrator.MapStoryFields(info, issue);

        Assert.Equal("Incoming Writer", issue.Writer);
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(0, null)]
    [InlineData(-1, null)]
    public void MapStoryFields_ReadsAlternateCountFromComicInfo(int infoValue, int? expected)
    {
        var info = new ComicInfo { AlternateCount = infoValue };
        var issue = new Issue();

        CeLibraryMigrator.MapStoryFields(info, issue);

        Assert.Equal(expected, issue.AlternateCount);
    }

    [Fact]
    public void MapStoryFields_DefaultBehavior_OverwritesAlternateCountEvenWhenIncomingIsUnset()
    {
        var info = new ComicInfo { AlternateCount = 0 };
        var issue = new Issue { AlternateCount = 7 };

        CeLibraryMigrator.MapStoryFields(info, issue);

        Assert.Null(issue.AlternateCount);
    }

    [Fact]
    public void MapStoryFields_OnlyIfBlank_PreservesExistingAlternateCount()
    {
        var info = new ComicInfo { AlternateCount = 0 };
        var issue = new Issue { AlternateCount = 7 };

        CeLibraryMigrator.MapStoryFields(info, issue, onlyIfBlank: true);

        Assert.Equal(7, issue.AlternateCount);
    }
}
