using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests;

public class CollectionServiceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly PaperbunkrDbContext _context;

    public CollectionServiceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_collection_service_test_{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        _context = new PaperbunkrDbContext(options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private int AddSeries(string name = "Series")
    {
        var series = new Series { Name = name };
        _context.Series.Add(series);
        _context.SaveChanges();
        return series.Id;
    }

    private int AddSmartList(SmartListTargetKind kind)
    {
        var list = new SmartList { Name = "list", TargetKind = kind, RootGroup = new SmartListConditionGroup() };
        _context.SmartLists.Add(list);
        _context.SaveChanges();
        return list.Id;
    }

    [Fact]
    public void Create_AppendsAtEndOfSortOrder()
    {
        var a = CollectionService.Create(_context, "A");
        var b = CollectionService.Create(_context, "B");
        Assert.Equal(0, a.SortOrder);
        Assert.Equal(1, b.SortOrder);
    }

    [Fact]
    public void Rename_UpdatesName()
    {
        var collection = CollectionService.Create(_context, "Old");
        CollectionService.Rename(_context, collection.Id, "New");
        Assert.Equal("New", _context.Collections.Find(collection.Id)!.Name);
    }

    [Fact]
    public void Delete_CascadesCollectionItems()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();
        CollectionService.AddItems(_context, collection.Id, seriesIds: [seriesId]);

        CollectionService.Delete(_context, collection.Id);

        Assert.Null(_context.Collections.Find(collection.Id));
        Assert.Empty(_context.CollectionItems.Where(ci => ci.CollectionId == collection.Id));
    }

    [Fact]
    public void Reorder_AssignsSortOrderByPosition()
    {
        var a = CollectionService.Create(_context, "A");
        var b = CollectionService.Create(_context, "B");
        var c = CollectionService.Create(_context, "C");

        CollectionService.Reorder(_context, [c.Id, a.Id]);

        Assert.Equal(0, _context.Collections.Find(c.Id)!.SortOrder);
        Assert.Equal(1, _context.Collections.Find(a.Id)!.SortOrder);
        Assert.Equal(2, _context.Collections.Find(b.Id)!.SortOrder);
    }

    [Fact]
    public void AddItems_IsIdempotent_SkipsAlreadyPresentTargets()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();

        CollectionService.AddItems(_context, collection.Id, seriesIds: [seriesId]);
        CollectionService.AddItems(_context, collection.Id, seriesIds: [seriesId]);

        Assert.Single(_context.CollectionItems.Where(ci => ci.CollectionId == collection.Id));
    }

    [Fact]
    public void AddItems_SkipsStaleIdThatDoesNotExist()
    {
        var collection = CollectionService.Create(_context, "C");
        CollectionService.AddItems(_context, collection.Id, seriesIds: [999999]);
        Assert.Empty(_context.CollectionItems.Where(ci => ci.CollectionId == collection.Id));
    }

    [Fact]
    public void RemoveTargets_RemovesMatchingItems()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();
        CollectionService.AddItems(_context, collection.Id, seriesIds: [seriesId]);

        CollectionService.RemoveTargets(_context, collection.Id, seriesIds: [seriesId]);

        Assert.Empty(_context.CollectionItems.Where(ci => ci.CollectionId == collection.Id));
    }

    [Fact]
    public void ReorderItems_AssignsSortOrderByPosition()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesA = AddSeries("A");
        int seriesB = AddSeries("B");
        CollectionService.AddItems(_context, collection.Id, seriesIds: [seriesA, seriesB]);

        var items = _context.CollectionItems.Where(ci => ci.CollectionId == collection.Id).OrderBy(ci => ci.SortOrder).ToList();
        CollectionService.ReorderItems(_context, collection.Id, [items[1].Id, items[0].Id]);

        Assert.Equal(0, _context.CollectionItems.Find(items[1].Id)!.SortOrder);
        Assert.Equal(1, _context.CollectionItems.Find(items[0].Id)!.SortOrder);
    }

    [Fact]
    public void SetIssueSmartList_SetsTheSlot()
    {
        var collection = CollectionService.Create(_context, "C");
        int listId = AddSmartList(SmartListTargetKind.Issue);

        CollectionService.SetIssueSmartList(_context, collection.Id, listId);

        Assert.Equal(listId, _context.Collections.Find(collection.Id)!.IssueSmartListId);
    }

    [Fact]
    public void SetSeriesSmartList_SetsTheSlot()
    {
        var collection = CollectionService.Create(_context, "C");
        int listId = AddSmartList(SmartListTargetKind.Series);

        CollectionService.SetSeriesSmartList(_context, collection.Id, listId);

        Assert.Equal(listId, _context.Collections.Find(collection.Id)!.SeriesSmartListId);
    }

    [Fact]
    public void SetNovelSmartList_SetsTheSlot()
    {
        var collection = CollectionService.Create(_context, "C");
        int listId = AddSmartList(SmartListTargetKind.Novel);

        CollectionService.SetNovelSmartList(_context, collection.Id, listId);

        Assert.Equal(listId, _context.Collections.Find(collection.Id)!.NovelSmartListId);
    }

    [Fact]
    public void SetIssueSmartList_KindMismatch_IsALoggedNoOp()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesListId = AddSmartList(SmartListTargetKind.Series);

        CollectionService.SetIssueSmartList(_context, collection.Id, seriesListId);

        Assert.Null(_context.Collections.Find(collection.Id)!.IssueSmartListId);
    }

    [Fact]
    public void ClearSeriesSmartList_NullsTheSlot()
    {
        var collection = CollectionService.Create(_context, "C");
        int listId = AddSmartList(SmartListTargetKind.Series);
        CollectionService.SetSeriesSmartList(_context, collection.Id, listId);

        CollectionService.ClearSeriesSmartList(_context, collection.Id);

        Assert.Null(_context.Collections.Find(collection.Id)!.SeriesSmartListId);
    }

    [Fact]
    public void DeletingUnderlyingSmartList_SetsNullOnTheCollection()
    {
        var collection = CollectionService.Create(_context, "C");
        int listId = AddSmartList(SmartListTargetKind.Issue);
        CollectionService.SetIssueSmartList(_context, collection.Id, listId);

        _context.SmartLists.Remove(_context.SmartLists.Find(listId)!);
        _context.SaveChanges();

        Assert.Null(_context.Collections.Find(collection.Id)!.IssueSmartListId);
    }

    [Fact]
    public void IsSmart_TrueOnlyWhenARuleSlotIsSet()
    {
        var collection = CollectionService.Create(_context, "C");
        Assert.False(_context.Collections.Find(collection.Id)!.IsSmart);

        int listId = AddSmartList(SmartListTargetKind.Issue);
        CollectionService.SetIssueSmartList(_context, collection.Id, listId);

        Assert.True(_context.Collections.Find(collection.Id)!.IsSmart);
    }

    private int AddIssue(int seriesId, string number)
    {
        var issue = new Issue { SeriesId = seriesId, Number = number };
        _context.Issues.Add(issue);
        _context.SaveChanges();
        return issue.Id;
    }

    private List<int?> IssueOrder(int collectionId) =>
        _context.CollectionItems.Where(ci => ci.CollectionId == collectionId)
            .OrderBy(ci => ci.SortOrder).ThenBy(ci => ci.Id).Select(ci => ci.IssueId).ToList();

    [Fact]
    public void RemoveTargets_ReturnsWhatItRemovedAndKeepsTheIssue()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();
        int a = AddIssue(seriesId, "1");
        int b = AddIssue(seriesId, "2");
        CollectionService.AddItems(_context, collection.Id, issueIds: [a, b]);

        var removal = CollectionService.RemoveTargets(_context, collection.Id, issueIds: [b, 9999]);

        var item = Assert.Single(removal.Items);
        Assert.Equal(b, item.IssueId);
        Assert.Equal(1, item.SortOrder);
        Assert.False(item.WasCover);
        Assert.Equal(new int?[] { a }, IssueOrder(collection.Id));
        Assert.NotNull(_context.Issues.Find(b));
    }

    [Fact]
    public void RemoveTargets_NothingMatching_ReturnsEmpty()
    {
        var collection = CollectionService.Create(_context, "C");

        var removal = CollectionService.RemoveTargets(_context, collection.Id, issueIds: [1]);

        Assert.Equal(0, removal.Count);
    }

    [Fact]
    public void Restore_PutsItemsBackInPlaceAndRestoresTheCoverChoice()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();
        int a = AddIssue(seriesId, "1");
        int b = AddIssue(seriesId, "2");
        int c = AddIssue(seriesId, "3");
        CollectionService.AddItems(_context, collection.Id, issueIds: [a, b, c]);
        int coverItem = _context.CollectionItems.Single(ci => ci.IssueId == b).Id;
        CollectionService.SetIdentity(_context, collection.Id, null, CollectionCoverStyle.Mosaic, coverItem);

        var removal = CollectionService.RemoveTargets(_context, collection.Id, issueIds: [b]);
        Assert.Null(_context.Collections.Find(collection.Id)!.CoverMemberItemId);

        int restored = CollectionService.Restore(_context, removal);

        Assert.Equal(1, restored);
        Assert.Equal(new int?[] { a, b, c }, IssueOrder(collection.Id));
        Assert.Equal(_context.CollectionItems.Single(ci => ci.IssueId == b).Id, _context.Collections.Find(collection.Id)!.CoverMemberItemId);
    }

    [Fact]
    public void Restore_SkipsItemsAddedAgainOrDeleted()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();
        int a = AddIssue(seriesId, "1");
        int b = AddIssue(seriesId, "2");
        CollectionService.AddItems(_context, collection.Id, issueIds: [a, b]);
        var removal = CollectionService.RemoveTargets(_context, collection.Id, issueIds: [a, b]);
        CollectionService.AddItems(_context, collection.Id, issueIds: [a]);
        _context.Issues.Remove(_context.Issues.Find(b)!);
        _context.SaveChanges();

        Assert.Equal(0, CollectionService.Restore(_context, removal));
        Assert.Equal(new int?[] { a }, IssueOrder(collection.Id));
    }

    [Fact]
    public void Restore_CollectionDeleted_DoesNothing()
    {
        var collection = CollectionService.Create(_context, "C");
        int seriesId = AddSeries();
        CollectionService.AddItems(_context, collection.Id, seriesIds: [seriesId]);
        var removal = CollectionService.RemoveTargets(_context, collection.Id, seriesIds: [seriesId]);
        CollectionService.Delete(_context, collection.Id);

        Assert.Equal(0, CollectionService.Restore(_context, removal));
        Assert.Empty(_context.CollectionItems);
    }

    [Fact]
    public void HoldingAll_ListsOnlyCollectionsWithEveryTarget()
    {
        var both = CollectionService.Create(_context, "Both");
        var one = CollectionService.Create(_context, "One");
        int seriesId = AddSeries();
        int a = AddIssue(seriesId, "1");
        int b = AddIssue(seriesId, "2");
        CollectionService.AddItems(_context, both.Id, issueIds: [a, b]);
        CollectionService.AddItems(_context, one.Id, issueIds: [a]);

        Assert.Equal(new[] { both.Id }, CollectionService.HoldingAll(_context, issueIds: [a, b]));
        Assert.Equal(2, CollectionService.HoldingAll(_context, issueIds: [a]).Count);
        Assert.Empty(CollectionService.HoldingAll(_context, seriesIds: [seriesId]));
        Assert.Empty(CollectionService.HoldingAll(_context));
    }
}
