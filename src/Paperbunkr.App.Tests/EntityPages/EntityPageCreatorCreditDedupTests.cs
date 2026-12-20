using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.EntityPages;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EntityPageCreatorCreditDedupTests : IDisposable
{
    private readonly string? _oldPath = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"pb_creator_credit_dedup_{Guid.NewGuid():N}");

    private PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_folder, "library.db")}").Options);

    public EntityPageCreatorCreditDedupTests()
    {
        Directory.CreateDirectory(_folder);
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_folder, "library.db");
        using var context = Context();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _oldPath;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void CreatorCredits_SuppressOnlyUniqueMatchesAndKeepLocalReadStateAndProviderContinuation()
    {
        int creatorId;
        int linkedIssueId;
        int fallbackIssueId;
        using (var context = Context())
        {
            var creator = new Creator { Name = "Credit Dedup Creator" };
            var linkedSeries = new Series { Name = "Linked Series" };
            var fallbackSeries = new Series { Name = "Fallback Series" };
            context.Creators.Add(creator);
            context.Series.AddRange(linkedSeries, fallbackSeries);
            context.SaveChanges();

            var linkedIssue = new Issue { SeriesId = linkedSeries.Id, Number = "1", PageCount = 10, LastPageRead = 10 };
            var fallbackIssue = new Issue { SeriesId = fallbackSeries.Id, Number = "2", PageCount = 10, LastPageRead = 4 };
            context.Issues.AddRange(linkedIssue, fallbackIssue);
            context.SaveChanges();
            creatorId = creator.Id;
            linkedIssueId = linkedIssue.Id;
            fallbackIssueId = fallbackIssue.Id;
            context.CreatorCredits.AddRange(
                new CreatorCredit { CreatorId = creatorId, IssueId = linkedIssueId, Role = "Writer" },
                new CreatorCredit { CreatorId = creatorId, IssueId = fallbackIssueId, Role = "Artist" });
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Issue,
                EntityId = linkedIssueId,
                Provider = ComicProvider.VerseDB,
                ExternalId = "versedb-linked-issue",
            });
            context.SaveChanges();
        }

        var page = Page();
        page.Load(ComicMetadataEntityKind.Creator, creatorId);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Null(page.ErrorMessage);
        Assert.Contains(page.VisibleAppearances, issue => issue.Id == linkedIssueId && issue.IsRead);
        Assert.Contains(page.VisibleAppearances, issue => issue.Id == fallbackIssueId && !issue.IsRead);

        VerseDbRelationRow[] displayedRows;
        using (var context = Context())
        {
            var section = Section();
            var remoteItems = new[]
            {
                new EntityRelatedItem
                {
                    ExternalId = "versedb-linked-issue",
                    RelatedEntityKind = ComicMetadataEntityKind.Issue,
                    Name = "Linked Series · #1",
                },
                new EntityRelatedItem
                {
                    ExternalId = "versedb-fallback-issue",
                    RelatedEntityKind = ComicMetadataEntityKind.Issue,
                    Name = "Fallback Series · #2",
                },
            };
            Assert.Equal(2, page.BuildRelationRows(context, remoteItems).Count);
            displayedRows = page.BuildRelationRowsForSection(context, section, remoteItems).ToArray();

            section.SetStored(displayedRows, 18, "2", EntityRelatedListStatus.Partial, null);
            Assert.Empty(section.Items);
            Assert.Equal(18, section.Total);
            Assert.Equal("2", section.NextPage);
            Assert.True(section.HasMore);
        }
    }

    [Fact]
    public void CreatorCredits_RetainAmbiguousAndUnmatchedRemoteIssues()
    {
        int creatorId;
        using (var context = Context())
        {
            var creator = new Creator { Name = "Ambiguous Credit Creator" };
            var ambiguousSeriesA = new Series { Name = "Ambiguous Series" };
            var ambiguousSeriesB = new Series { Name = "Ambiguous Series" };
            context.Creators.Add(creator);
            context.Series.AddRange(ambiguousSeriesA, ambiguousSeriesB);
            context.SaveChanges();

            var creditedIssue = new Issue { SeriesId = ambiguousSeriesA.Id, Number = "1", PageCount = 10 };
            var duplicateIssue = new Issue { SeriesId = ambiguousSeriesB.Id, Number = "1", PageCount = 10 };
            context.Issues.AddRange(creditedIssue, duplicateIssue);
            context.SaveChanges();
            creatorId = creator.Id;
            context.CreatorCredits.Add(new CreatorCredit { CreatorId = creatorId, IssueId = creditedIssue.Id, Role = "Writer" });
            context.SaveChanges();
        }

        var page = Page();
        page.Load(ComicMetadataEntityKind.Creator, creatorId);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Null(page.ErrorMessage);

        using var readContext = Context();
        var rows = page.BuildRelationRowsForSection(readContext, Section(), new[]
        {
            new EntityRelatedItem
            {
                ExternalId = "ambiguous-fallback-issue",
                RelatedEntityKind = ComicMetadataEntityKind.Issue,
                Name = "Ambiguous Series · #1",
            },
            new EntityRelatedItem
            {
                ExternalId = "unmatched-issue",
                RelatedEntityKind = ComicMetadataEntityKind.Issue,
                Name = "A Series With No Local Match",
            },
        });

        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, row => row.ExternalId == "ambiguous-fallback-issue");
        Assert.Contains(rows, row => row.ExternalId == "unmatched-issue");
    }

    private static VerseDbRelationSection Section() => new("CreatorCredits", "VerseDB credits",
        EntityRelationKind.Credits, _ => Task.CompletedTask);

    private MetadataEntityDetailScreenViewModel Page() => new(() => { }, _ => { }, _ => { }, Context,
        (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
}
