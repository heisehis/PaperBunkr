using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class AddFb2MobiBookFormatMigrationTests : IDisposable
{
    private const string PriorMigration = "20260901195401_AddBookReaderErgonomicsAndAnnotations";
    private readonly string _dbPath;

    public AddFb2MobiBookFormatMigrationTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_fb2mobiformat_migration_test_{Guid.NewGuid():N}.db");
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
    public void Migration_LeavesSchemaUnchanged_AndNewFormatValuesRoundTrip()
    {
        using (var context = CreateContext())
        {
            context.Database.Migrate();
            context.Books.Add(new Book { Title = "An FB2 Book", Format = BookFormat.Fb2, FilePath = @"C:\b\one.fb2", AddedTime = new DateTime(2024, 1, 1) });
            context.Books.Add(new Book { Title = "A MOBI Book", Format = BookFormat.Mobi, FilePath = @"C:\b\two.mobi", AddedTime = new DateTime(2024, 1, 1) });
            context.SaveChanges();
        }

        using (var context = CreateContext())
        {
            var fb2Book = context.Books.Single(b => b.Title == "An FB2 Book");
            var mobiBook = context.Books.Single(b => b.Title == "A MOBI Book");
            Assert.Equal(BookFormat.Fb2, fb2Book.Format);
            Assert.Equal(BookFormat.Mobi, mobiBook.Format);
        }

        using (var context = CreateContext())
        {
            context.GetService<IMigrator>().Migrate(PriorMigration);

            var bookCount = context.Database
                .SqlQueryRaw<long>("SELECT COUNT(*) AS Value FROM Books")
                .Single();
            Assert.Equal(2, bookCount);
        }
    }
}
