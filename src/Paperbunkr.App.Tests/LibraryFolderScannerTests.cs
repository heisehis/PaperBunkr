using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Tests;

public class LibraryFolderScannerTests : IDisposable
{
    [Fact]
    public async Task ScanAllAsync_EmbeddedCreditsPopulateAllFourEntityIndexes()
    {
        var info = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Uncanny", Number = "1",
            Characters = "Storm", Teams = "X-Men", Locations = "Westchester", Writer = "Claremont" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Uncanny 001.cbz"), 1, info);
        AddWatchedFolder(_scanRoot);
        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());
        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Equal("Storm", Assert.Single(context.Characters).Name);
        Assert.Equal("X-Men", Assert.Single(context.Teams).Name);
        Assert.Equal("Westchester", Assert.Single(context.Locations).Name);
        Assert.Equal("Claremont", Assert.Single(context.Creators).Name);
    }

    [Fact]
    public async Task SyncMetadataAsync_NewlyEmbeddedCreditsPopulateAllFourEntityIndexes()
    {
        string path = Path.Combine(_scanRoot, "Uncanny 001.cbz");
        CbzFixture.Create(path, 1, new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Uncanny", Number = "1" });
        AddWatchedFolder(_scanRoot);
        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());
        File.Delete(path);
        CbzFixture.Create(path, 1, new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Uncanny", Number = "1",
            Characters = "Storm", Teams = "X-Men", Locations = "Westchester", Writer = "Claremont" });
        await CreateScanner().SyncMetadataAsync(new Progress<(int, int)>());
        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Single(context.CharacterAppearances);
        Assert.Single(context.TeamAppearances);
        Assert.Single(context.LocationAppearances);
        Assert.Single(context.CreatorCredits);
    }

    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _dbOptions;
    private readonly string _scanRoot;

    public LibraryFolderScannerTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_scanner_db_test_{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Database.EnsureCreated();

        _scanRoot = Path.Combine(Path.GetTempPath(), $"paperbunkr_scanner_root_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_scanRoot);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
            if (Directory.Exists(_scanRoot)) Directory.Delete(_scanRoot, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private LibraryFolderScanner CreateScanner() => new(() => new PaperbunkrDbContext(_dbOptions));

    private void AddWatchedFolder(string path)
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.WatchedFolders.Add(new WatchedFolder { Path = path });
        context.SaveChanges();
    }

    [Fact]
    public async Task ScanAllAsync_CreatesSeriesAndIssue_FromParsedFilename()
    {
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
        Assert.Equal(1, result.SeriesTouched);

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Kilo Station", series.Name);

        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.Equal(new[] { issue.Id }, result.AddedIssueIds);
        Assert.Null(issue.Number);
        Assert.Null(issue.Year);
        Assert.Equal("12", issue.EffectiveNumber());
        Assert.Equal(2021, issue.EffectiveYear());
        Assert.Equal(series.Id, issue.SeriesId);

        var numberProposal = Assert.Single(issue.MetadataProposals, p => p.Field == MetadataProposalField.Number);
        Assert.Equal("12", numberProposal.ProposedValue);
        Assert.Equal(MetadataProposalSource.FilenameParser, numberProposal.Source);
        Assert.Equal(MetadataProposalStatus.Accepted, numberProposal.Status);
        Assert.NotNull(numberProposal.ResolvedAt);
    }

    [Fact]
    public async Task ScanAllAsync_PromptPolicy_CreatesPendingProposal_EffectiveValueStaysNullUntilAccepted()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().MetadataResolutionPolicy = MetadataResolutionPolicy.Prompt;
            context.SaveChanges();
        }

        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context2 = new PaperbunkrDbContext(_dbOptions);
        var issue = Assert.Single(context2.Issues.Include(i => i.MetadataProposals));
        Assert.Null(issue.EffectiveNumber());
        var numberProposal = Assert.Single(issue.MetadataProposals, p => p.Field == MetadataProposalField.Number);
        Assert.Equal(MetadataProposalStatus.Pending, numberProposal.Status);
        Assert.Null(numberProposal.ResolvedAt);
    }

    [Fact]
    public async Task ScanAllAsync_ReScanning_IsIdempotent_NoDuplicates()
    {
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);
        var scanner = CreateScanner();
        var first = await scanner.ScanAllAsync(new Progress<(int, int)>());

        var second = await scanner.ScanAllAsync(new Progress<(int, int)>());

        var firstDiagnostics = Assert.IsType<LibraryFolderScanDiagnostics>(first.Diagnostics);
        Assert.Equal(1, firstDiagnostics.AvailableWatchedFolders);
        Assert.Equal(1, firstDiagnostics.FilePathsEnumerated);
        Assert.Equal(1, firstDiagnostics.SupportedComicFiles);
        Assert.Equal(0, firstDiagnostics.AlreadyTrackedPaths);
        Assert.Equal(1, firstDiagnostics.CandidateFiles);
        Assert.Equal(1, firstDiagnostics.IssuesImported);
        Assert.True(firstDiagnostics.EnumerationAndFiltering >= TimeSpan.Zero);
        Assert.True(firstDiagnostics.ImportProcessing >= TimeSpan.Zero);
        Assert.True(firstDiagnostics.TotalScan >= firstDiagnostics.EnumerationAndFiltering + firstDiagnostics.ImportProcessing);

        Assert.Equal(0, second.IssuesAdded);
        var secondDiagnostics = Assert.IsType<LibraryFolderScanDiagnostics>(second.Diagnostics);
        Assert.Equal(1, secondDiagnostics.FilePathsEnumerated);
        Assert.Equal(1, secondDiagnostics.SupportedComicFiles);
        Assert.Equal(1, secondDiagnostics.AlreadyTrackedPaths);
        Assert.Equal(0, secondDiagnostics.CandidateFiles);
        Assert.Equal(0, secondDiagnostics.IssuesImported);
        var snapshot = Assert.IsType<LibraryScanPresenceSnapshot>(first.PresenceSnapshot);
        Assert.True(snapshot.TryGetExists(Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz"), out bool present));
        Assert.True(present);
        Assert.True(snapshot.TryGetExists(Path.Combine(_scanRoot, "gone.cbz"), out bool missing));
        Assert.False(missing);
        Assert.False(snapshot.TryGetExists(Path.Combine(Path.GetTempPath(), "outside.cbz"), out _));
        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Single(context.Issues);
    }

    [Fact]
    public async Task ScanAllAsync_PresenceSnapshot_ExcludesUnavailableWatchedFolders()
    {
        string unavailable = Path.Combine(_scanRoot, "not-mounted");
        AddWatchedFolder(unavailable);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        var snapshot = Assert.IsType<LibraryScanPresenceSnapshot>(result.PresenceSnapshot);
        Assert.False(snapshot.TryGetExists(Path.Combine(unavailable, "gone.cbz"), out _));
    }

    [Fact]
    public async Task ScanAllAsync_DontReimportRemovedFiles_On_SkipsBlacklistedPath()
    {
        string path = Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz");
        CbzFixture.Create(path, pageCount: 1);
        AddWatchedFolder(_scanRoot);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().DontReimportRemovedFiles = true;
            context.RemovedFilePaths.Add(new RemovedFilePath { FilePath = path, RemovedAtUtc = DateTime.UtcNow });
            context.SaveChanges();
        }

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesAdded);
        var diagnostics = Assert.IsType<LibraryFolderScanDiagnostics>(result.Diagnostics);
        Assert.Equal(1, diagnostics.FilePathsEnumerated);
        Assert.Equal(1, diagnostics.SupportedComicFiles);
        Assert.Equal(1, diagnostics.CandidateFiles);
        Assert.Equal(0, diagnostics.IssuesImported);
        using var verifyContext = new PaperbunkrDbContext(_dbOptions);
        Assert.Empty(verifyContext.Issues);
    }

    [Fact]
    public async Task ScanAllAsync_DontReimportRemovedFiles_Off_ImportsBlacklistedPathNormally()
    {
        string path = Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz");
        CbzFixture.Create(path, pageCount: 1);
        AddWatchedFolder(_scanRoot);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.RemovedFilePaths.Add(new RemovedFilePath { FilePath = path, RemovedAtUtc = DateTime.UtcNow });
            context.SaveChanges();
        }

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
    }

    [Fact]
    public async Task ScanAllAsync_ARemovedEntryWhoseFileWasKept_StaysRemoved_EvenWithTheSettingOff()
    {
        string path = Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz");
        CbzFixture.Create(path, pageCount: 1);
        AddWatchedFolder(_scanRoot);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.RemovedFilePaths.Add(new RemovedFilePath { FilePath = path, RemovedAtUtc = DateTime.UtcNow, KeepFile = true });
            context.SaveChanges();
        }

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesAdded);
        using var verifyContext = new PaperbunkrDbContext(_dbOptions);
        Assert.Empty(verifyContext.Issues);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task ImportNewFilesAsync_ARemovedEntryWhoseFileWasKept_IsNotImportedAgain_EvenWithTheSettingOff()
    {
        string path = Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz");
        CbzFixture.Create(path, pageCount: 1);
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.RemovedFilePaths.Add(new RemovedFilePath { FilePath = path, RemovedAtUtc = DateTime.UtcNow, KeepFile = true });
            context.SaveChanges();
        }

        var result = await CreateScanner().ImportNewFilesAsync(new[] { path }, new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesAdded);
    }

    [Fact]
    public async Task ImportNewFilesAsync_DontReimportRemovedFiles_On_SkipsBlacklistedPath()
    {
        string path = Path.Combine(_scanRoot, "Kilo Station 012 (2021).cbz");
        CbzFixture.Create(path, pageCount: 1);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().DontReimportRemovedFiles = true;
            context.RemovedFilePaths.Add(new RemovedFilePath { FilePath = path, RemovedAtUtc = DateTime.UtcNow });
            context.SaveChanges();
        }

        var result = await CreateScanner().ImportNewFilesAsync(new[] { path }, new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesAdded);
    }

    [Fact]
    public async Task ScanAllAsync_MultipleNewIssuesSameSeries_ShareOneSeriesRow()
    {
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 001 (2020).cbz"), pageCount: 1);
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 002 (2020).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(2, result.IssuesAdded);
        Assert.Equal(1, result.SeriesTouched);
        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Single(context.Series);
        Assert.Equal(2, context.Issues.Count());
    }

    [Fact]
    public async Task ScanAllAsync_ExistingSeries_AddsIssueToIt_NotADuplicateSeries()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.Series.Add(new Series { Name = "Kilo Station" });
            context.SaveChanges();
        }

        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 003 (2022).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var verify = new PaperbunkrDbContext(_dbOptions);
        Assert.Single(verify.Series);
        Assert.Single(verify.Issues);
    }

    [Fact]
    public async Task ScanAllAsync_TwoSeriesShareAName_StillImports_IntoTheOlderOne()
    {
        int olderId;
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var older = new Series { Name = "Kilo Station" };
            context.Series.AddRange(older, new Series { Name = "kilo station" });
            context.SaveChanges();
            olderId = older.Id;
        }

        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 003 (2022).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
        using var verify = new PaperbunkrDbContext(_dbOptions);
        Assert.Equal(2, verify.Series.Count());
        Assert.Equal(olderId, verify.Issues.Single().SeriesId);
    }

    [Fact]
    public async Task ScanAllAsync_IgnoresUnsupportedExtensions()
    {
        File.WriteAllText(Path.Combine(_scanRoot, "notes.txt"), "hello");
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesAdded);
    }

    [Fact]
    public async Task ScanAllAsync_ReportsProgress()
    {
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 001 (2020).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);
        var reports = new List<(int Done, int Total)>();

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>(reports.Add));

        Assert.Equal((0, 1), reports.First());
        Assert.Equal((1, 1), reports.Last());
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedComicInfo_WinsOverMisleadingFilename()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "Real Series",
            Number = "3",
            Volume = 2,
            Year = 2023,
            Writer = "Real Writer",
            Publisher = "Real Publisher",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "Real Series 099 (1999).cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Real Series", series.Name);
        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.Equal("3", issue.Number);
        Assert.Equal("2", issue.Volume);
        Assert.Equal(2023, issue.Year);
        Assert.Equal("Real Writer", issue.Writer);
        Assert.Equal("Real Publisher", issue.Publisher);
        Assert.Empty(issue.MetadataProposals);
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedComicInfoWithPagePosition_ImportsSpreadPositionOntoTheFlaggedPage()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Spread Series" };
        embedded.Pages.Add(new cYo.Projects.ComicRack.Engine.ComicPageInfo
        {
            ImageIndex = 1,
            PagePosition = cYo.Projects.ComicRack.Engine.ComicPagePosition.Near,
        });
        CbzFixture.Create(Path.Combine(_scanRoot, "Spread Series 001 (2020).cbz"), pageCount: 3, embedded);
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
        using var context = new PaperbunkrDbContext(_dbOptions);
        var issue = Assert.Single(context.Issues);
        var page = Assert.Single(context.IssuePages.Where(p => p.IssueId == issue.Id));
        Assert.Equal(1, page.PageNumber);
        Assert.Equal(PageSpreadPosition.Near, page.SpreadPosition);
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedComicInfoMissingAField_FallsBackToFilenameForThatFieldOnly()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "Real Series",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "Real Series 007 (2018).cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Real Series", series.Name);
        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.Equal("7", issue.EffectiveNumber());
        Assert.Equal(2018, issue.EffectiveYear());
    }

    [Fact]
    public async Task ScanAllAsync_MalformedComicInfoXml_FallsBackToFilenameParsing()
    {
        string path = Path.Combine(_scanRoot, "Kilo Station 005 (2019).cbz");
        using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
        {
            var page = zip.CreateEntry("page_000.png");
            using (var pageStream = page.Open())
            {
                using var bitmap = new System.Drawing.Bitmap(16, 16);
                bitmap.Save(pageStream, System.Drawing.Imaging.ImageFormat.Png);
            }

            var infoEntry = zip.CreateEntry("ComicInfo.xml");
            using var infoStream = infoEntry.Open();
            byte[] garbage = "<not-valid-xml this is broken"u8.ToArray();
            infoStream.Write(garbage, 0, garbage.Length);
        }
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Kilo Station", series.Name);
        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.Equal("5", issue.EffectiveNumber());
        Assert.Equal(2019, issue.EffectiveYear());
    }

    [Fact]
    public async Task ScanAllAsync_PaperbunkrSidecar_RestoresRatingAndTagDetails()
    {
        var source = new Issue { Rating = 4f, BookCondition = "Fine" };
        source.Tags.Add(new IssueTag { Field = IssueTagField.Tags, Value = "Time Travel", Category = "Theme", Weight = IssueTagWeight.Core });
        string path = Path.Combine(_scanRoot, "Sidecar Series 001 (2020).cbz");
        using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
        {
            using var stream = zip.CreateEntry("paperbunkr.json").Open();
            stream.Write(Paperbunkr.Data.CeMigration.PaperbunkrSidecar.FromIssue(source).ToJsonBytes());
        }
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var issue = Assert.Single(context.Issues.Include(i => i.Tags));
        Assert.Equal(4f, issue.Rating);
        Assert.Equal("Fine", issue.BookCondition);
        var tag = Assert.Single(issue.Tags);
        Assert.Equal(("Time Travel", "Theme", IssueTagWeight.Core), (tag.Value, tag.Category, tag.Weight));
    }

    private void SetPromptPolicy()
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.GetOrCreateAppSettings().MetadataResolutionPolicy = MetadataResolutionPolicy.Prompt;
        context.SaveChanges();
    }

    private void SeedSeries(string name)
    {
        using var context = new PaperbunkrDbContext(_dbOptions);
        context.Series.Add(new Series { Name = name });
        context.SaveChanges();
    }

    [Fact]
    public async Task ScanAllAsync_TpbWithExistingBaseSeries_FoldsIntoIt()
    {
        SetPromptPolicy();
        SeedSeries("Batman");

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Batman: Court of Owls", Format = "TPB" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Batman Court of Owls 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        var result = await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesAdded);
        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Batman", series.Name);
        var issue = Assert.Single(context.Issues);
        Assert.Equal(series.Id, issue.SeriesId);
    }

    [Fact]
    public async Task ScanAllAsync_TpbWithNoMatchingBaseSeries_CreatesNewSeriesUnderRawName()
    {
        SetPromptPolicy();

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Batman: Court of Owls", Format = "TPB" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Batman Court of Owls 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Batman: Court of Owls", series.Name);
    }

    [Fact]
    public async Task ScanAllAsync_TpbVolumeWording_FoldsIntoExistingSeries()
    {
        SetPromptPolicy();
        SeedSeries("Batman");

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Batman Vol. 1", Format = "Trade Paperback" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Batman Vol 1.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Batman", series.Name);
    }

    [Fact]
    public async Task ScanAllAsync_PunctuationVariantSeriesName_FoldsIntoExistingSeries()
    {
        SetPromptPolicy();

        var first = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Cataclysm: The Ultimates", Number = "1" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Cataclysm 001.cbz"), pageCount: 1, first);
        AddWatchedFolder(_scanRoot);
        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        var second = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Cataclysm - The Ultimates", Number = "2" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Cataclysm 002.cbz"), pageCount: 1, second);
        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Cataclysm: The Ultimates", series.Name);
        Assert.Equal(2, context.Issues.Count(i => i.SeriesId == series.Id));
    }

    [Fact]
    public async Task ScanAllAsync_NonTpbFormat_DoesNotFold()
    {
        SetPromptPolicy();
        SeedSeries("Batman");

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Batman: Court of Owls", Format = "Annual" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Batman Court of Owls 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        Assert.Equal(2, context.Series.Count());
        Assert.Contains(context.Series, s => s.Name == "Batman");
        Assert.Contains(context.Series, s => s.Name == "Batman: Court of Owls");
    }

    [Fact]
    public async Task ScanAllAsync_TpbExactRawNameMatch_UsesItDirectly_NoStrippingAttempted()
    {
        SeedSeries("Batman");

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Batman", Format = "TPB" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Batman 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Batman", series.Name);
        var issue = Assert.Single(context.Issues);
        Assert.Equal(series.Id, issue.SeriesId);
    }

    [Fact]
    public async Task SyncMetadataAsync_FillsBlankFields_PreservesExistingOnes()
    {
        string cbzPath = Path.Combine(_scanRoot, "already-linked.cbz");
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Writer = "Embedded Writer",
            Publisher = "Embedded Publisher",
        };
        CbzFixture.Create(cbzPath, pageCount: 1, embedded);

        int issueId;
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Existing Series" };
            context.Series.Add(series);
            var issue = new Issue { Series = series, FilePath = cbzPath, Writer = "Existing Writer" };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
        }

        var result = await CreateScanner().SyncMetadataAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesUpdated);
        using var verify = new PaperbunkrDbContext(_dbOptions);
        var updated = verify.Issues.Single(i => i.Id == issueId);
        Assert.Equal("Existing Writer", updated.Writer);
        Assert.Equal("Embedded Publisher", updated.Publisher);
    }

    [Fact]
    public async Task ResyncSeriesFromFileAsync_EmbeddedSeriesDisagreesWithCurrent_Reassigns()
    {
        string cbzPath = Path.Combine(_scanRoot, "will-of-iron-05.cbz");
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Warhammer 40,000: Will of Iron" };
        CbzFixture.Create(cbzPath, pageCount: 1, embedded);

        int issueId;
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Warhammer 40" };
            context.Series.Add(series);
            var issue = new Issue { Series = series, FilePath = cbzPath };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
        }

        var result = await CreateScanner().ResyncSeriesFromFileAsync(new Progress<(int, int)>());

        Assert.Equal(1, result.IssuesReassigned);
        using var verify = new PaperbunkrDbContext(_dbOptions);
        var issue2 = verify.Issues.Include(i => i.Series).Single(i => i.Id == issueId);
        Assert.Equal("Warhammer 40,000: Will of Iron", issue2.Series!.Name);
        Assert.DoesNotContain(verify.Series, s => s.Name == "Warhammer 40");
    }

    [Fact]
    public async Task ResyncSeriesFromFileAsync_EmbeddedSeriesMatchesCurrent_NoOp()
    {
        string cbzPath = Path.Combine(_scanRoot, "already-correct.cbz");
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Correct Series" };
        CbzFixture.Create(cbzPath, pageCount: 1, embedded);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Correct Series" };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, FilePath = cbzPath });
            context.SaveChanges();
        }

        var result = await CreateScanner().ResyncSeriesFromFileAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesReassigned);
        using var verify = new PaperbunkrDbContext(_dbOptions);
        Assert.Single(verify.Series);
    }

    [Fact]
    public async Task ResyncSeriesFromFileAsync_MissingFile_SkippedGracefully()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Existing Series" };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, FilePath = Path.Combine(_scanRoot, "does-not-exist.cbz") });
            context.SaveChanges();
        }

        var result = await CreateScanner().ResyncSeriesFromFileAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesReassigned);
    }

    [Fact]
    public async Task ResyncSeriesFromFileAsync_NoEmbeddedInfo_FallsBackGracefully_NoReassign()
    {
        string cbzPath = Path.Combine(_scanRoot, "no-embedded-info.cbz");
        CbzFixture.Create(cbzPath, pageCount: 1);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Existing Series" };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, FilePath = cbzPath });
            context.SaveChanges();
        }

        var result = await CreateScanner().ResyncSeriesFromFileAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesReassigned);
    }

    [Fact]
    public async Task SyncMetadataAsync_MissingFile_SkippedGracefully()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Existing Series" };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, FilePath = Path.Combine(_scanRoot, "does-not-exist.cbz") });
            context.SaveChanges();
        }

        var result = await CreateScanner().SyncMetadataAsync(new Progress<(int, int)>());

        Assert.Equal(0, result.IssuesUpdated);
    }

    [Fact]
    public async Task SyncMetadataAsync_ReRunAfterFullSync_ReportsNoFurtherUpdates()
    {
        string cbzPath = Path.Combine(_scanRoot, "already-linked.cbz");
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Writer = "Embedded Writer" };
        CbzFixture.Create(cbzPath, pageCount: 1, embedded);

        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Existing Series" };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, FilePath = cbzPath });
            context.SaveChanges();
        }

        var scanner = CreateScanner();
        var first = await scanner.SyncMetadataAsync(new Progress<(int, int)>());
        var second = await scanner.SyncMetadataAsync(new Progress<(int, int)>());

        Assert.Equal(1, first.IssuesUpdated);
        Assert.Equal(0, second.IssuesUpdated);
    }

    [Fact]
    public async Task SyncMetadataAsync_AcrossSeveralPages_UpdatesEveryIssueOnce()
    {
        var ids = new List<int>();
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Existing Series" };
            context.Series.Add(series);
            for (int i = 0; i < 6; i++)
            {
                string cbzPath = Path.Combine(_scanRoot, $"paged-{i}.cbz");
                CbzFixture.Create(cbzPath, pageCount: 1, new cYo.Projects.ComicRack.Engine.ComicInfo { Publisher = $"Publisher {i}" });
                var issue = new Issue { Series = series, FilePath = cbzPath };
                context.Issues.Add(issue);
                context.SaveChanges();
                ids.Add(issue.Id);
            }

            context.Issues.Remove(context.Issues.Single(i => i.Id == ids[2]));
            context.SaveChanges();
            ids.RemoveAt(2);
        }

        var scanner = CreateScanner();
        scanner.PageSize = 2;
        var reported = new List<(int Done, int Total)>();
        var result = await scanner.SyncMetadataAsync(new SyncProgress(reported));

        Assert.Equal(5, result.IssuesUpdated);
        Assert.Equal((5, 5), reported[^1]);
        using var verify = new PaperbunkrDbContext(_dbOptions);
        Assert.All(verify.Issues.Where(i => ids.Contains(i.Id)).ToList(), issue => Assert.StartsWith("Publisher ", issue.Publisher));
        Assert.Equal(0, (await scanner.SyncMetadataAsync(new Progress<(int, int)>())).IssuesUpdated);
    }

    private sealed class SyncProgress(List<(int Done, int Total)> sink) : IProgress<(int Done, int Total)>
    {
        public void Report((int Done, int Total) value)
        {
            lock (sink)
            {
                sink.Add(value);
            }
        }
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedMangaYesAndRightToLeft_NewSeries_SetsContentTypeAndReadingMode()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Manga = cYo.Projects.ComicRack.Engine.MangaYesNo.YesAndRightToLeft,
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Manga, series.ContentType);
        Assert.Equal(ReadingMode.RightToLeft, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedManga_ExistingSeries_NeverOverwritesItsContentType()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.Series.Add(new Series { Name = "One Piece", ContentType = ContentType.Comic, ReadingMode = ReadingMode.LeftToRight });
            context.SaveChanges();
        }

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Manga = cYo.Projects.ComicRack.Engine.MangaYesNo.YesAndRightToLeft,
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(verify.Series);
        Assert.Equal(ContentType.Comic, series.ContentType);
        Assert.Equal(ReadingMode.LeftToRight, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_NoEmbeddedManga_NewSeries_LeavesContentTypeAtItsDefault()
    {
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 001 (2020).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Unknown, series.ContentType);
    }

    [Fact]
    public async Task ScanAllAsync_LanguageIsoJapanese_NoEmbeddedManga_NewSeries_SetsContentTypeMangaAndRightToLeft()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            LanguageISO = "ja",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Manga, series.ContentType);
        Assert.Equal(ReadingMode.RightToLeft, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_LanguageIsoKorean_NewSeries_SetsContentTypeManhwaAndWebtoon()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "Solo Leveling",
            LanguageISO = "ko",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "Solo Leveling 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Manhwa, series.ContentType);
        Assert.Equal(ReadingMode.Webtoon, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedMangaFieldPresent_LanguageIsoIgnored()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Manga = cYo.Projects.ComicRack.Engine.MangaYesNo.No,
            LanguageISO = "ja",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Comic, series.ContentType);
        Assert.Equal(ReadingMode.LeftToRight, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_LanguageIsoHeuristic_ExistingSeries_NeverOverwritesItsContentType()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.Series.Add(new Series { Name = "One Piece", ContentType = ContentType.Comic, ReadingMode = ReadingMode.LeftToRight });
            context.SaveChanges();
        }

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            LanguageISO = "ja",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(verify.Series);
        Assert.Equal(ContentType.Comic, series.ContentType);
        Assert.Equal(ReadingMode.LeftToRight, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_PublisherMatch_NoEmbeddedManga_NewSeries_SetsContentTypeAndReadingMode()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Publisher = "Viz Media",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Manga, series.ContentType);
        Assert.Equal(ReadingMode.RightToLeft, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_PublisherMatch_ExistingSeries_NeverOverwritesItsContentType()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.Series.Add(new Series { Name = "One Piece", ContentType = ContentType.Comic, ReadingMode = ReadingMode.LeftToRight });
            context.SaveChanges();
        }

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Publisher = "Viz Media",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(verify.Series);
        Assert.Equal(ContentType.Comic, series.ContentType);
        Assert.Equal(ReadingMode.LeftToRight, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_EmbeddedMangaFieldPresent_PublisherIgnored()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Manga = cYo.Projects.ComicRack.Engine.MangaYesNo.No,
            Publisher = "Viz Media",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Comic, series.ContentType);
        Assert.Equal(ReadingMode.LeftToRight, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_PublisherMatch_LanguageIsoAlsoPresentButDisagrees_PublisherWins()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "Real Comic",
            Publisher = "Marvel",
            LanguageISO = "ja",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "Real Comic 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Comic, series.ContentType);
        Assert.Equal(ReadingMode.LeftToRight, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_NoPublisherMatch_FallsThroughToLanguageIso()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo
        {
            Series = "One Piece",
            Publisher = "Some Indie Publisher",
            LanguageISO = "ja",
        };
        CbzFixture.Create(Path.Combine(_scanRoot, "One Piece 001.cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal(ContentType.Manga, series.ContentType);
        Assert.Equal(ReadingMode.RightToLeft, series.ReadingMode);
    }

    [Fact]
    public async Task ScanAllAsync_AutomaticPolicy_SeriesMismatch_AttachesToFilenameSeries_CreatesAcceptedProposal()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Embedded Name", Number = "1" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Filename Name 001 (2020).cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context.Series);
        Assert.Equal("Filename Name", series.Name);
        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.Equal(series.Id, issue.SeriesId);

        var proposal = Assert.Single(issue.MetadataProposals, p => p.Field == MetadataProposalField.Series);
        Assert.Equal("Embedded Name", proposal.CurrentValue);
        Assert.Equal("Filename Name", proposal.ProposedValue);
        Assert.Equal(MetadataProposalStatus.Accepted, proposal.Status);
        Assert.NotNull(proposal.ResolvedAt);
    }

    [Fact]
    public async Task ScanAllAsync_PromptPolicy_SeriesMismatch_StaysOnEmbeddedSeries_CreatesPendingProposal()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            context.GetOrCreateAppSettings().MetadataResolutionPolicy = MetadataResolutionPolicy.Prompt;
            context.SaveChanges();
        }

        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Embedded Name", Number = "1" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Filename Name 001 (2020).cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context2 = new PaperbunkrDbContext(_dbOptions);
        var series = Assert.Single(context2.Series);
        Assert.Equal("Embedded Name", series.Name);
        var issue = Assert.Single(context2.Issues.Include(i => i.MetadataProposals));
        Assert.Equal(series.Id, issue.SeriesId);

        var proposal = Assert.Single(issue.MetadataProposals, p => p.Field == MetadataProposalField.Series);
        Assert.Equal(MetadataProposalStatus.Pending, proposal.Status);
        Assert.Null(proposal.ResolvedAt);
    }

    [Fact]
    public async Task ScanAllAsync_SeriesNamesMatch_NoProposalCreated()
    {
        var embedded = new cYo.Projects.ComicRack.Engine.ComicInfo { Series = "Kilo Station", Number = "1" };
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 001 (2020).cbz"), pageCount: 1, embedded);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.DoesNotContain(issue.MetadataProposals, p => p.Field == MetadataProposalField.Series);
    }

    [Fact]
    public async Task ScanAllAsync_NoEmbeddedInfo_NoSeriesProposalCreated()
    {
        CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 001 (2020).cbz"), pageCount: 1);
        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var context = new PaperbunkrDbContext(_dbOptions);
        var issue = Assert.Single(context.Issues.Include(i => i.MetadataProposals));
        Assert.DoesNotContain(issue.MetadataProposals, p => p.Field == MetadataProposalField.Series);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(2, false)]
    [InlineData(8, true)]
    public void ShouldRunContentTypeSweep_GatesOnSevenDayInterval(int? daysAgo, bool expected)
    {
        DateTime nowUtc = new(2026, 9, 2, 0, 0, 0, DateTimeKind.Utc);
        DateTime? lastRunUtc = daysAgo is null ? null : nowUtc.AddDays(-daysAgo.Value);

        Assert.Equal(expected, LibraryFolderScanner.ShouldRunContentTypeSweep(lastRunUtc, nowUtc));
    }

    [Fact]
    public void RunContentTypeSweepIfDue_ClassifiesUnknownSeriesWithMatchingPublisher()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "One Piece", ContentType = ContentType.Unknown };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, Publisher = "Viz Media" });
            context.SaveChanges();
        }

        CreateScanner().RunContentTypeSweepIfDue();

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var updated = Assert.Single(verify.Series);
        Assert.Equal(ContentType.Manga, updated.ContentType);
        Assert.Equal(ReadingMode.RightToLeft, updated.ReadingMode);
        Assert.NotNull(verify.GetOrCreateAppSettings().LastContentTypeSweepUtc);
    }

    [Fact]
    public void RunContentTypeSweepIfDue_NoMatchingPublisher_LeavesSeriesUnknown()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "Some Series", ContentType = ContentType.Unknown };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, Publisher = "Some Indie Publisher" });
            context.SaveChanges();
        }

        CreateScanner().RunContentTypeSweepIfDue();

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var updated = Assert.Single(verify.Series);
        Assert.Equal(ContentType.Unknown, updated.ContentType);
    }

    [Fact]
    public void RunContentTypeSweepIfDue_NotYetDue_DoesNothing()
    {
        using (var context = new PaperbunkrDbContext(_dbOptions))
        {
            var series = new Series { Name = "One Piece", ContentType = ContentType.Unknown };
            context.Series.Add(series);
            context.Issues.Add(new Issue { Series = series, Publisher = "Viz Media" });
            context.GetOrCreateAppSettings().LastContentTypeSweepUtc = DateTime.UtcNow.AddDays(-1);
            context.SaveChanges();
        }

        CreateScanner().RunContentTypeSweepIfDue();

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var updated = Assert.Single(verify.Series);
        Assert.Equal(ContentType.Unknown, updated.ContentType);
    }

    [Fact]
    public async Task ScanAllAsync_MetronInfoIds_LinkTheNewIssue()
    {
        string cbz = CbzFixture.Create(Path.Combine(_scanRoot, "Kilo Station 004 (2022).cbz"), pageCount: 1);
        using (var zip = System.IO.Compression.ZipFile.Open(cbz, System.IO.Compression.ZipArchiveMode.Update))
        using (var writer = new StreamWriter(zip.CreateEntry("MetronInfo.xml").Open()))
        {
            writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\"?><MetronInfo><IDS><ID source=\"Metron\" primary=\"true\">290431</ID><ID source=\"Grand Comics Database\">543</ID></IDS><Series id=\"65478\"><Name>Kilo Station</Name></Series><Number>4</Number></MetronInfo>");
        }

        AddWatchedFolder(_scanRoot);

        await CreateScanner().ScanAllAsync(new Progress<(int, int)>());

        using var verify = new PaperbunkrDbContext(_dbOptions);
        var issue = verify.Issues.Single();
        Assert.Equal(543, issue.GcdIssueId);
        var links = verify.ComicMetadataExternalIds.ToList();
        Assert.Equal("290431", links.Single(l => l.EntityKind == ComicMetadataEntityKind.Issue && l.EntityId == issue.Id).ExternalId);
        Assert.Equal("65478", links.Single(l => l.EntityKind == ComicMetadataEntityKind.Series && l.EntityId == issue.SeriesId).ExternalId);
    }
}
