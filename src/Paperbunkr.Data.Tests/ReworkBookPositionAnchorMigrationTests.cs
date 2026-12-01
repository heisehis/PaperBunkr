using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class ReworkBookPositionAnchorMigrationTests : IDisposable
{
    private const string PriorMigration = "20260906175855_AddScanMissingFileHandling";
    private readonly string _dbPath;

    public ReworkBookPositionAnchorMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_positionanchor_migration_test_{Guid.NewGuid():N}.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private PaperbunkrDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PaperbunkrDbContext(options);
    }

    [Fact]
    public void Migration_DeletesBookmarksAndResetsLastChapterIndex_AndNewColumnsWorkAfterward()
    {
        long bookId;
        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PriorMigration);

            context.Database.ExecuteSqlRaw(
                "INSERT INTO Books (Title, Format, FilePath, AddedTime, LastChapterIndex, LastCharacterOffset) VALUES ('Legacy Book', 'Epub', 'C:\\x.epub', {0}, 3, 250)",
                DateTime.UtcNow.ToString("O"));
            bookId = context.Database.SqlQueryRaw<long>("SELECT last_insert_rowid()").ToList().Single();

            context.Database.ExecuteSqlRaw(
                "INSERT INTO BookBookmarks (BookId, ChapterIndex, CharacterOffset, Excerpt, CreatedTime) VALUES ({0}, 2, 80, 'legacy excerpt', {1})",
                bookId, DateTime.UtcNow.ToString("O"));
        }

        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate("20260907060613_ReworkBookPositionAnchor");

            Assert.Empty(context.BookBookmarks);

            var book = context.Books.Where(b => b.Id == bookId)
                .Select(b => new { b.LastChapterIndex, b.LastBlockId, b.LastProgressionFraction })
                .Single();
            Assert.Equal(0, book.LastChapterIndex);
            Assert.Null(book.LastBlockId);
            Assert.Null(book.LastProgressionFraction);

            var bookCols = context.Database
                .SqlQueryRaw<string>("SELECT name FROM pragma_table_info('Books') WHERE name IN ('LastBlockId', 'LastProgressionFraction', 'LastCharacterOffset');")
                .ToList();
            Assert.Contains("LastBlockId", bookCols);
            Assert.Contains("LastProgressionFraction", bookCols);
            Assert.DoesNotContain("LastCharacterOffset", bookCols);

            var bookmarkCols = context.Database
                .SqlQueryRaw<string>("SELECT name FROM pragma_table_info('BookBookmarks') WHERE name IN ('BlockId', 'ProgressionFraction', 'CharacterOffset');")
                .ToList();
            Assert.Contains("BlockId", bookmarkCols);
            Assert.Contains("ProgressionFraction", bookmarkCols);
            Assert.DoesNotContain("CharacterOffset", bookmarkCols);
        }

        using (var context = CreateContext())
        {
            context.Database.Migrate();
        }

        using (var context = CreateContext())
        {
            var book = context.Books.Single(b => b.Id == bookId);
            book.LastBlockId = "pb-p7";
            book.LastProgressionFraction = 0.4;
            context.BookBookmarks.Add(new BookBookmark
            {
                BookId = (int)bookId, ChapterIndex = 1, BlockId = "pb-p3", ProgressionFraction = 0.1,
                Excerpt = "fresh excerpt", CreatedTime = DateTime.UtcNow,
            });
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var book = context.Books.Single(b => b.Id == bookId);
            Assert.Equal("pb-p7", book.LastBlockId);
            Assert.Equal(0.4, book.LastProgressionFraction);

            var bookmark = context.BookBookmarks.Single();
            Assert.Equal("pb-p3", bookmark.BlockId);
            Assert.Equal(0.1, bookmark.ProgressionFraction);
        }
    }
}
