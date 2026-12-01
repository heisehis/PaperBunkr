using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Paperbunkr.Data;

public class PaperbunkrDbContextFactory : IDesignTimeDbContextFactory<PaperbunkrDbContext>
{
    public PaperbunkrDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PaperbunkrDbContext>();
        string dbPath = PaperbunkrDbContext.GetDefaultDatabasePath();
        optionsBuilder.UseSqlite($"Data Source={dbPath}");
        return new PaperbunkrDbContext(optionsBuilder.Options);
    }
}
