using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class EntityImageSweepTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"pb_sweep_{Guid.NewGuid():N}.db");
    private PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_path}").Options);
    public EntityImageSweepTests()
    {
        using var context = Context();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Uncanny" };
        var issue1 = new Issue { Series = series, Number = "1" };
        var issue2 = new Issue { Series = series, Number = "2" };
        for (int i = 1; i <= 23; i++)
        {
            context.Characters.Add(new Character { Id = i, Name = $"Character {i}" });
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Character,
                EntityId = i, Provider = ComicProvider.Metron, ExternalId = i.ToString() });
        }
        context.CharacterAppearances.AddRange(new CharacterAppearance { CharacterId = 23, Issue = issue1 },
            new CharacterAppearance { CharacterId = 23, Issue = issue2 });
        context.SaveChanges();
    }
    private string RetryPath => _path + ".retry.txt";
    public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); File.Delete(_path); File.Delete(RetryPath); }
    private sealed class Source(bool fail, List<string> calls) : IEntityProfileSource
    {
        public Task<EntityProfile?> GetEntityProfileAsync(ComicMetadataEntityKind kind, string id, CancellationToken ct)
        {
            calls.Add(id);
            return fail ? Task.FromException<EntityProfile?>(new HttpRequestException("Offline")) : Task.FromResult<EntityProfile?>(null);
        }
    }

    [Fact]
    public async Task MostAppearancesFirst_AndAtMostTheBatchPerRun()
    {
        var calls = new List<string>();
        var completion = new EntityProfileCompletion(Context, (_, _) => new Source(false, calls));
        var result = await new EntityImageSweep(Context, completion).RunAsync(null, default, batchSize: 20);
        Assert.Equal(20, result.Checked);
        Assert.Equal(20, calls.Count);
        Assert.Equal("23", calls[0]);
        using var context = Context();
        Assert.Equal(3, EntityImageSweep.Candidates(context, 100).Count);
        Assert.False(result.StoppedOnFailure);
    }

    [Fact]
    public void DefaultBatch_IsOneHundred() => Assert.Equal(100, EntityImageSweep.DefaultBatchSize);

    [Fact]
    public async Task StopsAfterTwentyProviderFailuresInARow_WithoutStamping()
    {
        var calls = new List<string>();
        var completion = new EntityProfileCompletion(Context, (_, _) => new Source(true, calls));
        var result = await new EntityImageSweep(Context, completion).RunAsync(null, default);
        Assert.True(result.StoppedOnFailure);
        Assert.Equal(0, result.Checked);
        Assert.Equal(20, result.Failed);
        Assert.Equal(20, calls.Count);
        using var context = Context();
        Assert.Equal(23, EntityImageSweep.Candidates(context, 100).Count);
    }

    [Fact]
    public async Task OneBadEntry_DoesNotEndTheRun_AndRestsForADay_EvenAfterARestart()
    {
        var calls = new List<string>();
        var completion = new EntityProfileCompletion(Context, (_, _) => new FailingFor("23", calls));
        var now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

        var result = await new EntityImageSweep(Context, completion, RetryPath, () => now).RunAsync(null, default, batchSize: 20);

        Assert.False(result.StoppedOnFailure);
        Assert.Equal(19, result.Checked);
        Assert.Equal(1, result.Failed);
        using var context = Context();
        var saved = EntityImageRetryList.Load(RetryPath);
        var today = EntityImageSweep.Candidates(context, 100, saved, now.AddHours(1));
        Assert.Equal(3, today.Count);
        Assert.DoesNotContain(today, e => e.Id == 23);
        var tomorrow = EntityImageSweep.Candidates(context, 100, saved, now.AddHours(25));
        Assert.Equal(4, tomorrow.Count);
        Assert.Equal(23, tomorrow[^1].Id);
    }

    private sealed class FailingFor(string badId, List<string> calls) : IEntityProfileSource
    {
        public Task<EntityProfile?> GetEntityProfileAsync(ComicMetadataEntityKind kind, string id, CancellationToken ct)
        {
            calls.Add(id);
            return id == badId ? Task.FromException<EntityProfile?>(new HttpRequestException("Broken")) : Task.FromResult<EntityProfile?>(null);
        }
    }
}
