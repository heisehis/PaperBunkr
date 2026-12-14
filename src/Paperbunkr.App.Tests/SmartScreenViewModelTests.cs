using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class SmartScreenViewModelTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public SmartScreenViewModelTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_smart_vm_test_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;

        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
        }
        catch (IOException)
        {
        }
    }

    private static int CreateSeriesWithIssues(string seriesName, params string[] issueNumbers)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = seriesName };
        context.Series.Add(series);
        context.SaveChanges();

        foreach (var number in issueNumbers)
        {
            context.Issues.Add(new Issue { SeriesId = series.Id, Number = number });
        }

        context.SaveChanges();
        return series.Id;
    }

    private static int CreateSmartList(string name, params SmartListCondition[] conditions)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = new SmartList
        {
            Name = name,
            IsSystem = false,
            RootGroup = new SmartListConditionGroup { Mode = SmartListGroupMode.And, Conditions = conditions.ToList() },
        };
        context.SmartLists.Add(list);
        context.SaveChanges();
        return list.Id;
    }

    [Fact]
    public void LoadSmartList_PopulatesResults_MatchingBuildQuery()
    {
        CreateSeriesWithIssues("Series One", "1", "2");
        CreateSeriesWithIssues("Series Two", "1");
        int listId = CreateSmartList("Everything");

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);

        Assert.Equal(3, vm.Cards.Count);
        Assert.Equal("3", vm.MatchCountLabel);
        Assert.True(vm.HasResults);
    }

    [Fact]
    public async Task EnsureListLoadedAsync_OpensTheFirstCustomList_WithResultsAndSidebarCounts()
    {
        CreateSeriesWithIssues("Series One", "1", "2");
        CreateSeriesWithIssues("Series Two", "1");
        int listId = CreateSmartList("Everything");

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        await vm.EnsureListLoadedAsync();

        Assert.Equal("Everything", vm.ListName);
        Assert.Equal(3, vm.Cards.Count);
        Assert.Equal("3", vm.MatchCountLabel);
        var summary = Assert.Single(vm.CustomLists);
        Assert.Equal(listId, summary.Id);
        Assert.Equal(3, summary.MatchCount);
        Assert.True(summary.IsActive);
    }

    [Fact]
    public void EditingCondition_UpdatesResultsAndCount_Live()
    {
        int matchSeriesId = CreateSeriesWithIssues("Match Me", "1");
        CreateSeriesWithIssues("Skip Me", "1");
        var condition = new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = "Nonexistent" };
        int listId = CreateSmartList("Filtered", condition);

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);
        Assert.Empty(vm.Cards);
        Assert.False(vm.HasResults);
        Assert.Equal("0", vm.MatchCountLabel);

        vm.RootGroup!.Conditions[0].Value = "Match Me";

        Assert.True(vm.HasResults);
        var result = Assert.Single(vm.Cards);
        Assert.Equal(matchSeriesId, result.SeriesId);
        Assert.Equal("1", vm.MatchCountLabel);
    }

    [Fact]
    public void PlayEntranceAnimation_PlaysOnOpeningAList_NotOnEveryRuleEdit()
    {
        CreateSeriesWithIssues("Series One", "1");
        var condition = new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = "Nonexistent" };
        int listId = CreateSmartList("Filtered", condition);

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);
        Assert.True(vm.PlayEntranceAnimation);

        vm.PlayEntranceAnimation = false;
        vm.RootGroup!.Conditions[0].Value = "Series One";
        Assert.False(vm.PlayEntranceAnimation);
    }

    [Fact]
    public void Results_MapCoverBrushToEachIssuesOwnSeries_NotASharedBrush()
    {
        int seriesAId = CreateSeriesWithIssues("Series A", "1", "2");
        int seriesBId = CreateSeriesWithIssues("Series B", "1");
        int listId = CreateSmartList("Everything");

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);

        var expectedColorA = FirstStopColor(SeriesCardSample.CoverBrushFor("Series A"));
        var expectedColorB = FirstStopColor(SeriesCardSample.CoverBrushFor("Series B"));
        Assert.NotEqual(expectedColorA, expectedColorB);

        foreach (var result in vm.Cards)
        {
            var actualColor = FirstStopColor(result.CoverBrush);
            var expectedColor = result.SeriesId == seriesAId ? expectedColorA
                : result.SeriesId == seriesBId ? expectedColorB
                : throw new Xunit.Sdk.XunitException($"Unexpected SeriesId {result.SeriesId}");
            Assert.Equal(expectedColor, actualColor);
        }
    }

    [Fact]
    public void OpenCardCommand_InvokesGoToSeries_WithTheCardsSeriesId()
    {
        int seriesId = CreateSeriesWithIssues("Only Series", "1");
        int listId = CreateSmartList("Everything");
        int? navigatedSeriesId = null;
        var vm = new SmartScreenViewModel(goToSeries: id => navigatedSeriesId = id, goToBook: _ => { });
        vm.LoadSmartList(listId);

        vm.OpenCardCommand.Execute(vm.Cards[0]);

        Assert.Equal(seriesId, navigatedSeriesId);
    }

    private static Color FirstStopColor(IBrush brush) => Assert.IsAssignableFrom<IGradientBrush>(brush).GradientStops[0].Color;

    [Fact]
    public void RootGroup_AddConditionAndAddGroup_MutateTheTree_AndAGroupCanBeRemoved()
    {
        SeedSystemList("All Series");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.CreateNewCommand.Execute(null);

        var root = vm.RootGroup!;
        Assert.Empty(root.Conditions);
        Assert.Empty(root.ChildGroups);

        root.AddConditionCommand.Execute(null);
        root.AddGroupCommand.Execute(null);
        Assert.Single(root.Conditions);
        Assert.Single(root.ChildGroups);

        var child = root.ChildGroups[0];
        Assert.False(child.IsRoot);
        Assert.True(child.CanRemove);
        child.RemoveCommand.Execute(null);
        Assert.Empty(root.ChildGroups);
    }

    [Fact]
    public void RootGroup_CannotBeRemoved()
    {
        SeedSystemList("All Series");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.CreateNewCommand.Execute(null);

        Assert.True(vm.RootGroup!.IsRoot);
        Assert.False(vm.RootGroup.CanRemove);
    }

    [Fact]
    public void SelectingAllPropertiesField_RevealsTheSecondarySearchInDropdown_DefaultingToAll()
    {
        SeedSystemList("All Series");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.CreateNewCommand.Execute(null);
        vm.RootGroup!.AddConditionCommand.Execute(null);

        var row = vm.RootGroup.Conditions[0];
        Assert.False(row.IsAllPropertiesField);

        row.SelectedField = row.FieldOptions.Single(f => f.Field == Paperbunkr.Data.Entities.SmartListField.AllProperties);

        Assert.True(row.IsAllPropertiesField);
        Assert.Equal(Paperbunkr.Data.Entities.SearchMode.All, row.SelectedSearchMode.Mode);
        Assert.True(row.ShowCaseToggle);
    }

    [Fact]
    public void NestedOrGroup_PersistsThroughSaveAndReload_AndEvaluatesRecursively()
    {
        int zenithA = CreateSeriesWithIssues("Zenith A", "1");
        int zenithB = CreateSeriesWithIssues("Zenith B", "1");
        CreateSeriesWithIssues("Other", "1");
        SeedSystemList("All Series");

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.CreateNewCommand.Execute(null);

        var root = vm.RootGroup!;
        root.AddConditionCommand.Execute(null);
        root.Conditions[0].SelectedField = root.Conditions[0].FieldOptions.Single(f => f.Field == Paperbunkr.Data.Entities.SmartListField.SeriesName);
        root.Conditions[0].SelectedOperator = root.Conditions[0].OperatorOptions.Single(o => o.Operator == Paperbunkr.Data.Entities.SmartListOperator.Contains);
        root.Conditions[0].Value = "Zenith";

        root.AddGroupCommand.Execute(null);
        var child = root.ChildGroups[0];
        Assert.True(child.IsOr);
        child.AddConditionCommand.Execute(null);
        child.AddConditionCommand.Execute(null);
        child.Conditions[0].Value = "Zenith A";
        child.Conditions[1].Value = "Zenith B";

        vm.SaveCommand.Execute(null);

        var reloaded = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        reloaded.LoadSmartList(vm.CustomLists.Single().Id);
        Assert.Single(reloaded.RootGroup!.ChildGroups);
        Assert.True(reloaded.RootGroup.ChildGroups[0].IsOr);
        Assert.Equal(2, reloaded.RootGroup.ChildGroups[0].Conditions.Count);

        var matchedSeries = reloaded.Cards.Select(r => r.SeriesId).Distinct().OrderBy(x => x).ToList();
        Assert.Equal(new[] { zenithA, zenithB }.OrderBy(x => x), matchedSeries);
    }

    private static int SeedSystemList(string name)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = new SmartList { Name = name, IsSystem = true, SortOrder = context.SmartLists.Count() };
        context.SmartLists.Add(list);
        context.SaveChanges();
        return list.Id;
    }

    [Fact]
    public void BuiltInList_IsReadOnly_AndCannotBeDeleted()
    {
        int systemListId = SeedSystemList("All Series");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(systemListId);

        Assert.True(vm.IsReadOnly);
        Assert.False(vm.CanDeleteList);
        Assert.Equal("Copy to edit", vm.DuplicateLabel);

        vm.DeleteListCommand.Execute(null);

        using var verifyContext = PaperbunkrDb.CreateContext();
        Assert.True(verifyContext.SmartLists.Any(l => l.Id == systemListId));
    }

    [Fact]
    public void DeleteList_RemovesAtOnce_AndFallsBackToAnotherList()
    {
        SeedSystemList("All Series");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.CreateNewCommand.Execute(null);
        int id = vm.CustomLists.Single().Id;

        vm.DeleteListCommand.Execute(null);

        Assert.Empty(vm.CustomLists);
        Assert.Equal("All Series", vm.ListName);
        using var context = PaperbunkrDb.CreateContext();
        Assert.False(context.SmartLists.Any(l => l.Id == id));
    }

    [Fact]
    public void DeleteList_Undo_RestoresTheSameId_AndTheSmartCollectionThatPointedAtIt()
    {
        SeedSystemList("All Series");
        var toasts = new List<ToastRequest>();
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { }) { ShowToast = toasts.Add };
        vm.CreateNewCommand.Execute(null);
        int id = vm.CustomLists.Single().Id;
        int collectionId;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var collection = new Collection { Name = "Follows the list", IssueSmartListId = id };
            context.Collections.Add(collection);
            context.SaveChanges();
            collectionId = collection.Id;
        }

        vm.DeleteListCommand.Execute(null);
        toasts[^1].Actions!.Single().Command.Execute(null);

        Assert.Equal(id, vm.CustomLists.Single().Id);
        using var verify = PaperbunkrDb.CreateContext();
        Assert.Equal(id, verify.Collections.Single(c => c.Id == collectionId).IssueSmartListId);
    }

    [Fact]
    public void Edits_AreADraft_KeptAcrossListSwitches_UntilSaved()
    {
        CreateSeriesWithIssues("Match Me", "1");
        int first = CreateSmartList("First");
        int second = CreateSmartList("Second");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(first);
        Assert.False(vm.IsDirty);

        vm.RootGroup!.AddConditionCommand.Execute(null);
        vm.BeginRenameCommand.Execute(null);
        vm.RenameText = "Renamed";
        vm.CommitRenameCommand.Execute(null);
        Assert.True(vm.IsDirty);
        Assert.True(vm.CanSaveList);

        vm.LoadSmartList(second);
        Assert.False(vm.IsDirty);
        Assert.True(vm.CustomLists.Single(l => l.Id == first).IsDirty);
        using (var context = PaperbunkrDb.CreateContext())
        {
            Assert.Equal("First", context.SmartLists.Single(l => l.Id == first).Name);
        }

        vm.LoadSmartList(first);
        Assert.Equal("Renamed", vm.ListName);
        Assert.Single(vm.RootGroup!.Conditions);
        vm.SaveCommand.Execute(null);

        Assert.False(vm.IsDirty);
        using var verify = PaperbunkrDb.CreateContext();
        Assert.Equal("Renamed", verify.SmartLists.Single(l => l.Id == first).Name);
    }

    [Fact]
    public void Discard_PutsTheStoredRulesBack()
    {
        int listId = CreateSmartList("First");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);
        vm.RootGroup!.AddConditionCommand.Execute(null);

        vm.DiscardCommand.Execute(null);

        Assert.False(vm.IsDirty);
        Assert.Empty(vm.RootGroup!.Conditions);
    }

    [Fact]
    public void SaveAsNew_LeavesTheOriginalUntouched()
    {
        int listId = CreateSmartList("First");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);
        vm.RootGroup!.AddConditionCommand.Execute(null);

        vm.SaveAsNewCommand.Execute(null);

        Assert.Equal("First Copy", vm.ListName);
        Assert.Single(vm.RootGroup!.Conditions);
        vm.LoadSmartList(listId);
        Assert.False(vm.IsDirty);
        Assert.Empty(vm.RootGroup!.Conditions);
    }

    [Fact]
    public void RuleCounts_AndTheEmptyHint_NameTheRuleThatBlocksEverything()
    {
        CreateSeriesWithIssues("Match Me", "1", "2");
        var good = new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = "Match Me", SortOrder = 0 };
        var bad = new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = "Nobody", SortOrder = 1 };
        int listId = CreateSmartList("Blocked", good, bad);
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);

        Assert.True(vm.IsEmpty);
        Assert.Equal(new[] { "2 of 2", "0 of 2" }, vm.RootGroup!.Conditions.Select(c => c.RuleCountLabel));
        Assert.True(vm.RootGroup.Conditions[1].IsRuleEmpty);
        Assert.Contains("Nobody", vm.EmptyHint);
        Assert.True(vm.CanDropBlockingRule);

        vm.DropBlockingRuleCommand.Execute(null);

        Assert.Equal(2, vm.Cards.Count);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void Sentence_ReadsAsTheRules_AndAValueMenuCountsEachChoice()
    {
        CreateSeriesWithIssues("Alpha", "1", "2");
        CreateSeriesWithIssues("Beta", "1");
        var rule = new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = "Alpha" };
        int listId = CreateSmartList("Named", rule);
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);

        Assert.Equal(new[] { "Issues where", "Series", "is", "Alpha", "+ rule" }, vm.Sentence.Select(t => t.Text));

        var menu = vm.MenuFor(vm.Sentence.Single(t => t.Kind == SentenceTokenKind.Value))!;
        Assert.Equal(new[] { ("Alpha", "2"), ("Beta", "1") }, menu.Items.Select(i => (i.Label, i.Note)));
        menu.ChooseCommand.Execute(menu.Items[1]);

        Assert.Single(vm.Cards);
        Assert.Contains("Beta", vm.Sentence.Select(t => t.Text));
    }

    [Fact]
    public void MarkSelectionRead_MarksTheChosenIssues_AndUndoPutsThemBack()
    {
        CreateSeriesWithIssues("Series One", "1", "2");
        int listId = CreateSmartList("Everything");
        var toasts = new List<ToastRequest>();
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { }) { ShowToast = toasts.Add };
        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (var issue in context.Issues)
            {
                issue.PageCount = 20;
            }

            context.SaveChanges();
        }

        vm.LoadSmartList(listId);
        vm.ToggleSelectCommand.Execute(vm.Cards[0]);
        Assert.Equal("1 selected", vm.SelectionLabel);

        vm.MarkSelectionReadCommand.Execute(null);

        Assert.True(vm.Cards[0].IsFinished);
        Assert.False(vm.Cards[1].IsFinished);
        Assert.False(vm.HasSelection);

        toasts[^1].Actions!.Single().Command.Execute(null);

        Assert.False(vm.Cards[0].IsFinished);
    }

    [Fact]
    public void PinnedList_MovesToTheFrontOfTheRail()
    {
        CreateSmartList("First");
        int second = CreateSmartList("Second");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(second);

        vm.TogglePinCommand.Execute(null);

        Assert.Equal("Second", vm.RailLists[0].Name);
        Assert.True(vm.IsPinned);
        using var context = PaperbunkrDb.CreateContext();
        Assert.True(context.SmartLists.Single(l => l.Id == second).IsPinned);
    }

    [Fact]
    public void Wall_GroupsTheLists_AndEndsYoursWithTheNewTile()
    {
        CreateSeriesWithIssues("Series One", "1");
        SeedSystemList("All Series");
        CreateSmartList("Mine");
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });

        vm.ToggleWallCommand.Execute(null);

        Assert.Equal(new[] { "Yours", "Built in" }, vm.WallGroups.Select(g => g.Title));
        Assert.Equal("1 list", vm.WallGroups[0].CountLabel);
        Assert.True(vm.WallGroups[0].Tiles[^1].IsNewTile);
        Assert.NotNull(vm.WallGroups[0].Tiles[0].FrontCover);
    }

    [Fact]
    public void ShowWhy_PutsTheMatchedValueOnEachCover()
    {
        CreateSeriesWithIssues("Alpha", "1");
        var rule = new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = "Alpha" };
        int listId = CreateSmartList("Named", rule);
        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        vm.LoadSmartList(listId);

        vm.ShowWhy = true;
        Assert.Equal("Series is Alpha", vm.Cards[0].Why);

        vm.ShowWhy = false;
        Assert.Null(vm.Cards[0].Why);
    }

    private string? _originalPluginRoot;
    private string? _pluginRoot;

    private PluginHostService AttachGroupedPlugin(SmartScreenViewModel vm, out TestPluginApplication app)
    {
        _originalPluginRoot = PluginPaths.RootDirectory;
        _pluginRoot = Path.Combine(Path.GetTempPath(), $"pb-smart-grouped-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_pluginRoot);
        PluginPaths.RootDirectory = _pluginRoot;

        string dir = Path.Combine(_pluginRoot, "grouped-probe");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.xml"), """
            <Plugin key="grouped-probe" name="Grouped Probe">
              <Command hook="CreateBookList" key="grouped-probe.grouped" name="Grouped" script="grouped.csx" />
            </Plugin>
            """);
        File.WriteAllText(Path.Combine(dir, "grouped.csx"),
            "return Environment.App.GetLibraryBooks().GroupBy(b => b.SeriesId).Select(g => new PluginBookGroup(\"series \" + g.Key, g.ToList(), g.First().Id)).ToArray();");

        app = new TestPluginApplication();
        var host = new PluginHostService();
        host.InitializeForTests(new TestPluginEnvironment(app));
        vm.AttachHost(host);
        return host;
    }

    private void CleanUpPluginRoot()
    {
        if (_originalPluginRoot is not null)
        {
            PluginPaths.RootDirectory = _originalPluginRoot;
        }

        if (_pluginRoot is not null)
        {
            try { Directory.Delete(_pluginRoot, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task LoadPluginList_WithAGroupedResult_OpensTheOverlay_NotTheFlatResultsGrid()
    {
        int seriesId = CreateSeriesWithIssues("Dup Series", "1", "1");
        List<int> issueIds;
        using (var context = PaperbunkrDb.CreateContext())
        {
            issueIds = context.Issues.Where(i => i.SeriesId == seriesId).Select(i => i.Id).OrderBy(id => id).ToList();
        }

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        try
        {
            AttachGroupedPlugin(vm, out var app);
            app.Library = issueIds.Select(id => new Issue { Id = id, SeriesId = seriesId, Number = "1" }).ToList();

            var pluginSummary = Assert.Single(vm.PluginLists);
            await vm.SelectListCommand.ExecuteAsync(pluginSummary);

            Assert.True(vm.IsGroupedReviewOpen);
            Assert.Empty(vm.Cards);
            var row = Assert.Single(vm.GroupedReviewRows);
            Assert.Equal(2, row.Books.Count);
            Assert.Equal(issueIds[0], row.SelectedKeepIssueId);
        }
        finally
        {
            CleanUpPluginRoot();
        }
    }

    [Fact]
    public async Task GroupedReview_TogglingKeepAndSkip_UpdatesTheLiveDeleteCount()
    {
        int seriesId = CreateSeriesWithIssues("Dup Series", "1", "1");
        List<int> issueIds;
        using (var context = PaperbunkrDb.CreateContext())
        {
            issueIds = context.Issues.Where(i => i.SeriesId == seriesId).Select(i => i.Id).OrderBy(id => id).ToList();
        }

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        try
        {
            AttachGroupedPlugin(vm, out var app);
            app.Library = issueIds.Select(id => new Issue { Id = id, SeriesId = seriesId, Number = "1" }).ToList();
            await vm.SelectListCommand.ExecuteAsync(Assert.Single(vm.PluginLists));
            var row = Assert.Single(vm.GroupedReviewRows);

            Assert.Equal(1, vm.GroupedReviewDeleteCount);
            Assert.True(vm.HasGroupedReviewDeletions);

            row.IsSkipped = true;
            Assert.Equal(0, vm.GroupedReviewDeleteCount);
            Assert.False(vm.HasGroupedReviewDeletions);

            row.IsSkipped = false;
            row.SelectKeepCommand.Execute(row.Books[1]);
            Assert.Equal(1, vm.GroupedReviewDeleteCount);
            Assert.Equal(row.Books[1].Id, row.SelectedKeepIssueId);
        }
        finally
        {
            CleanUpPluginRoot();
        }
    }

    [Fact]
    public async Task ResolveAll_DeletesNonKeptBooksInNonSkippedGroups_LeavesSkippedGroupsUntouched()
    {
        int keptSeriesId = CreateSeriesWithIssues("Resolve Series", "1", "1");
        int skippedSeriesId = CreateSeriesWithIssues("Skip Series", "5", "5");
        List<int> resolveIds, skipIds;
        using (var context = PaperbunkrDb.CreateContext())
        {
            resolveIds = context.Issues.Where(i => i.SeriesId == keptSeriesId).Select(i => i.Id).OrderBy(id => id).ToList();
            skipIds = context.Issues.Where(i => i.SeriesId == skippedSeriesId).Select(i => i.Id).OrderBy(id => id).ToList();
        }

        var vm = new SmartScreenViewModel(goToSeries: _ => { }, goToBook: _ => { });
        try
        {
            AttachGroupedPlugin(vm, out var app);
            app.Library = resolveIds.Select(id => new Issue { Id = id, SeriesId = keptSeriesId, Number = "1" })
                .Concat(skipIds.Select(id => new Issue { Id = id, SeriesId = skippedSeriesId, Number = "5" }))
                .ToList();
            await vm.SelectListCommand.ExecuteAsync(Assert.Single(vm.PluginLists));

            var skipRow = vm.GroupedReviewRows.Single(r => r.Books.Any(b => b.Id == skipIds[0]));
            skipRow.IsSkipped = true;

            await vm.ResolveAllCommand.ExecuteAsync(null);
            Assert.True(vm.IsResolveArmed);
            await vm.ResolveAllCommand.ExecuteAsync(null);

            using var verifyContext = PaperbunkrDb.CreateContext();
            Assert.False(verifyContext.Issues.Any(i => i.Id == resolveIds[1]));
            Assert.True(verifyContext.Issues.Any(i => i.Id == resolveIds[0]));
            Assert.True(verifyContext.Issues.Any(i => i.Id == skipIds[0]));
            Assert.True(verifyContext.Issues.Any(i => i.Id == skipIds[1]));
        }
        finally
        {
            CleanUpPluginRoot();
        }
    }
}
