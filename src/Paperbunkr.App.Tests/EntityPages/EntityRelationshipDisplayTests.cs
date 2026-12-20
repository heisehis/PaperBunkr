using Avalonia;
using Avalonia.Controls;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views.EntityPages;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.EntityPages;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EntityRelationshipDisplayTests : IDisposable
{
    private readonly string? _oldPath = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"pb_relationships_{Guid.NewGuid():N}");
    private readonly int _ownerId;

    private PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_folder, "library.db")}").Options);

    public EntityRelationshipDisplayTests()
    {
        Directory.CreateDirectory(_folder);
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_folder, "library.db");
        using var context = Context();
        context.Database.EnsureCreated();
        var owner = new Character { Name = "Relationship page owner" };
        context.Characters.Add(owner);
        context.SaveChanges();
        _ownerId = owner.Id;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _oldPath;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    private EntityFact Fact(EntityFactKind kind, string name, ComicProvider provider, int position = 0) => new()
    {
        Kind = ComicMetadataEntityKind.Character,
        EntityId = _ownerId,
        FactKind = kind,
        Value = name,
        Position = position,
        SourceKind = EntityFactSourceKind.Provider,
        SourceProvider = provider,
    };

    private MetadataEntityDetailScreenViewModel Load()
    {
        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, _ => { }, Context,
            (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        page.Load(ComicMetadataEntityKind.Character, _ownerId);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Null(page.ErrorMessage);
        page.RefreshRelationshipDisplay();
        return page;
    }

    [Fact]
    public void ThousandAllies_AllRemainReachableWithAtMost48DisplayedAndLocalLinksBeyondTheFirstPage()
    {
        int localId;
        using (var context = Context())
        {
            context.EntityFacts.AddRange(Enumerable.Range(1, 1000)
                .Select(index => Fact(EntityFactKind.Ally, $"Ally {index:0000}", ComicProvider.ComicVine, index)));
            var local = new Character { Name = "Ally 0871" };
            context.Characters.Add(local);
            context.SaveChanges();
            localId = local.Id;
        }

        var page = Load();
        Assert.Equal(1000, page.RelationshipDisplayTotal);
        Assert.Equal(48, page.RelationshipDisplayRows.Count);
        Assert.Equal("Ally 0001", page.RelationshipDisplayRows[0].Name);
        Assert.True(page.HasMoreRelationshipDisplayRows);
        Assert.False(page.HasPreviousRelationshipDisplayPage);

        var visited = new HashSet<string>();
        EntityRelationshipDisplayRow? linked = null;
        while (true)
        {
            Assert.InRange(page.RelationshipDisplayRows.Count, 1, 48);
            foreach (var row in page.RelationshipDisplayRows)
            {
                Assert.True(visited.Add(row.Name));
                Assert.Equal("ComicVine", row.SourceLabel);
                Assert.Equal("Ally", row.Role);
                if (row.Name == "Ally 0871") linked = row;
            }

            if (!page.HasMoreRelationshipDisplayRows) break;
            Assert.True(page.LoadMoreRelationshipsCommand.CanExecute(null));
            page.LoadMoreRelationshipsCommand.Execute(null);
            TestDispatcher.Drain();
        }

        Assert.Equal(1000, visited.Count);
        Assert.Contains("Ally 1000", visited);
        Assert.False(page.LoadMoreRelationshipsCommand.CanExecute(null));
        Assert.NotNull(linked);
        Assert.Equal(localId, linked.LocalId);
        Assert.True(linked.HasLocalProfile);
        Assert.NotNull(linked.OpenCommand);
        int? opened = null;
        page.OpenEntity = (kind, id, _) => { Assert.Equal(ComicMetadataEntityKind.Character, kind); opened = id; };
        linked.OpenCommand.Execute(null);
        TestDispatcher.Drain();
        Assert.Equal(localId, opened);

        page.PreviousRelationshipDisplayPageCommand.Execute(null);
        TestDispatcher.Drain();
        Assert.Equal("Ally 0913", page.RelationshipDisplayRows[0].Name);
        Assert.True(page.HasMoreRelationshipDisplayRows);
    }

    [Fact]
    public void CanonicalProviderSetIsShownOnceAndNamesContainingSeparatorsStayWhole()
    {
        using (var context = Context())
        {
            context.EntityFacts.AddRange(
                Fact(EntityFactKind.Team, "Alpha · Beta", ComicProvider.Metron),
                Fact(EntityFactKind.Team, "Gamma", ComicProvider.Metron, 1),
                Fact(EntityFactKind.Team, "Alpha · Beta", ComicProvider.VerseDB),
                Fact(EntityFactKind.Team, "Lower priority team", ComicProvider.VerseDB, 1));
            context.SaveChanges();
        }

        var page = Load();
        Assert.Equal(new[] { "Alpha · Beta", "Gamma" }, page.RelationshipDisplayRows.Select(row => row.Name));
        Assert.All(page.RelationshipDisplayRows, row => Assert.Equal("Metron", row.SourceLabel));
        Assert.All(page.RelationshipDisplayRows, row => Assert.False(row.HasLocalProfile));
        Assert.False(page.HasRelationshipDisplayPagination);
        Assert.Equal("Teams & connections", page.RelationshipDisplayHeading);
    }

    [Theory]
    [InlineData(920, 3)]
    [InlineData(681, 3)]
    [InlineData(680, 1)]
    [InlineData(420, 1)]
    public void GridMatchesThePreviewBreakpointAndLeavesTheLastCardAtOneColumnWidth(double width, int columns)
    {
        var grid = new EntityRelationshipGrid();
        for (int index = 0; index < 4; index++) grid.Children.Add(new Border { Height = 40 });
        grid.Measure(new Size(width, double.PositiveInfinity));
        grid.Arrange(new Rect(new Point(), grid.DesiredSize));

        double expectedWidth = (width - (columns - 1) * 8) / columns;
        Assert.All(grid.Children, child => Assert.InRange(Math.Abs(expectedWidth - child.Bounds.Width), 0, 1));
        Assert.Equal(48, grid.Children[columns].Bounds.Y);
        Assert.Equal(0, grid.Children[columns].Bounds.X);
    }
}
