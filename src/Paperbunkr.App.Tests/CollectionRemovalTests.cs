using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.LibraryActions;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class CollectionRemovalTests : IDisposable
{
    private readonly string? _original;
    private readonly string _db;
    private readonly string _files;
    private readonly List<ToastRequest> _toasts = new();
    private readonly FakeDialogs _dialogs = new();

    public CollectionRemovalTests()
    {
        _original = PaperbunkrDbContext.DatabasePathOverride;
        _db = Path.Combine(Path.GetTempPath(), $"pb_collremove_{Guid.NewGuid():N}.db");
        _files = Path.Combine(Path.GetTempPath(), $"pb_collremove_files_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_files);
        PaperbunkrDbContext.DatabasePathOverride = _db;
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _original;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_db);
            Directory.Delete(_files, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class FakeDialogs : IDialogService
    {
        public bool Answer { get; set; } = true;

        public List<string> Messages { get; } = new();

        public Task<int> ShowAsync(ConfirmDialogRequest request) => Task.FromResult(Answer ? 0 : 1);

        public Task<bool> ConfirmAsync(string message, string? title = null, string confirmLabel = "Confirm", string cancelLabel = "Cancel", bool isDestructive = false)
        {
            Messages.Add(message);
            return Task.FromResult(Answer);
        }
    }

    private (int SeriesId, int[] IssueIds) SeedSeries(string name, int issues = 3)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = name };
        context.Series.Add(series);
        context.SaveChanges();
        var added = new List<Issue>();
        for (int i = 1; i <= issues; i++)
        {
            string path = Path.Combine(_files, $"{name} {i}.cbz");
            File.WriteAllText(path, "x");
            added.Add(new Issue { SeriesId = series.Id, Number = i.ToString(), FilePath = path });
        }

        context.Issues.AddRange(added);
        context.SaveChanges();
        return (series.Id, added.Select(i => i.Id).ToArray());
    }

    private static int SeedBook(string title)
    {
        using var context = PaperbunkrDb.CreateContext();
        var book = new Book { Title = title, Format = BookFormat.Epub, FilePath = $@"C:\books\{title}.epub" };
        context.Books.Add(book);
        context.SaveChanges();
        return book.Id;
    }

    private static int SeedCollection(string name, int[]? series = null, int[]? issues = null, int[]? books = null)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = CollectionService.Create(context, name);
        CollectionService.AddItems(context, collection.Id, series, issues, books);
        return collection.Id;
    }

    private static void AddSeriesRule(int collectionId, string seriesName)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = new SmartList
        {
            Name = "rule",
            TargetKind = SmartListTargetKind.Series,
            RootGroup = new SmartListConditionGroup
            {
                Mode = SmartListGroupMode.And,
                Conditions = [new SmartListCondition { Field = SmartListField.SeriesName, Operator = SmartListOperator.Is, Value = seriesName }],
            },
        };
        context.SmartLists.Add(list);
        context.SaveChanges();
        CollectionService.SetSeriesSmartList(context, collectionId, list.Id);
    }

    private static int[] IssueMembers(int collectionId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.CollectionItems.Where(ci => ci.CollectionId == collectionId && ci.IssueId != null)
            .OrderBy(ci => ci.SortOrder).Select(ci => ci.IssueId!.Value).ToArray();
    }

    private static int[] SeriesMembers(int collectionId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.CollectionItems.Where(ci => ci.CollectionId == collectionId && ci.SeriesId != null)
            .OrderBy(ci => ci.SortOrder).Select(ci => ci.SeriesId!.Value).ToArray();
    }

    private LibraryScreenViewModel NewVm() =>
        new(goDetail: _ => { }, goReaderForIssue: _ => { }, goToNewIssueProperties: (_, _, _) => { })
        {
            History = new MetadataEditHistoryService(),
            MetadataClipboard = new MetadataClipboardService(),
            Dialogs = _dialogs,
            ShowToastRequest = _toasts.Add,
        };

    private static void Run(System.Windows.Input.ICommand command, object? parameter)
    {
        command.Execute(parameter);
        TestDispatcher.Drain();
    }

    private static IEnumerable<ContextMenuEntry> Flatten(IEnumerable<ContextMenuEntry> entries)
    {
        foreach (var entry in entries)
        {
            yield return entry;
            foreach (var child in Flatten(entry.Children ?? Array.Empty<ContextMenuEntry>()))
            {
                yield return child;
            }
        }
    }

    private static List<ContextMenuEntry> Menu(IContextMenuProvider provider, object? target) =>
        Flatten(provider.BuildContextMenu(target) ?? Array.Empty<ContextMenuEntry>()).ToList();

    private static ContextMenuEntry? CollectionTick(IEnumerable<ContextMenuEntry> menu, string name) =>
        menu.FirstOrDefault(e => e.Header == name);

    [Fact]
    public void OneTile_IsRemovedWithoutAsking_AndUndoPutsItBack()
    {
        WithThemeAndTokens(() =>
        {
            var (_, ids) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites", issues: ids);
            var vm = NewVm();
            vm.SelectCollectionById(collectionId);

            Run(vm.RemoveMembersFromActiveCollectionCommand, vm.CollectionTiles[1]);

            Assert.Empty(_dialogs.Messages);
            Assert.Equal(new[] { ids[0], ids[2] }, IssueMembers(collectionId));
            Assert.Equal(2, vm.CollectionTiles.Count);
            var toast = Assert.Single(_toasts);
            Assert.Equal("Removed “Saga #2” from “Favourites”.", toast.Message);

            Run(Assert.Single(toast.Actions!).Command, null);

            Assert.Equal(ids, IssueMembers(collectionId));
            Assert.Equal(3, vm.CollectionTiles.Count);
            using var context = PaperbunkrDb.CreateContext();
            Assert.Equal(3, context.Issues.Count());
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeveralTiles_AskFirst(bool confirm)
    {
        WithThemeAndTokens(() =>
        {
            var (_, ids) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites", issues: ids);
            var vm = NewVm();
            vm.SelectCollectionById(collectionId);
            vm.ToggleMemberSelection(vm.CollectionTiles[0], false);
            vm.ToggleMemberSelection(vm.CollectionTiles[1], true);
            _dialogs.Answer = confirm;

            Run(vm.RemoveMemberSelectionCommand, null);

            Assert.Contains("Remove 2 items from “Favourites”?", Assert.Single(_dialogs.Messages));
            Assert.Equal(confirm ? new[] { ids[2] } : ids, IssueMembers(collectionId));
            Assert.Equal(confirm ? 0 : 2, vm.MemberSelectionCount);
        });
    }

    [Fact]
    public void IssueView_RemovesTheMemberSeries_AfterNamingIt()
    {
        WithThemeAndTokens(() =>
        {
            var (saga, ids) = SeedSeries("Saga");
            var (paper, _) = SeedSeries("Paper Girls");
            int collectionId = SeedCollection("Favourites", series: new[] { saga, paper });
            var vm = NewVm();
            vm.Granularity = LibraryContentGranularity.Issue;
            vm.SelectCollectionById(collectionId);
            var row = vm.VisibleIssueRows.First(r => r.Id == ids[0]);

            var entry = Menu(vm, row).Single(e => e.Header == "Remove series from Favourites");
            Run(entry.Command!, entry.CommandParameter);

            Assert.Contains("Remove the series “Saga” from “Favourites”?", Assert.Single(_dialogs.Messages));
            Assert.Equal(new[] { paper }, SeriesMembers(collectionId));
            Assert.All(vm.VisibleIssueRows, r => Assert.Equal(paper, r.SeriesId));
        });
    }

    [Fact]
    public void SeriesCard_RemovesOneSeriesWithoutAsking_AndHasNoEntryOutsideACollection()
    {
        WithThemeAndTokens(() =>
        {
            var (saga, _) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites", series: new[] { saga });
            var vm = NewVm();
            vm.Granularity = LibraryContentGranularity.Series;
            Assert.DoesNotContain(Menu(vm, vm.VisibleSeriesCards[0]), e => e.Header?.StartsWith("Remove from Favourites") == true);

            vm.SelectCollectionById(collectionId);
            var entry = Menu(vm, vm.VisibleSeriesCards[0]).Single(e => e.Header == "Remove from Favourites");
            Run(entry.Command!, entry.CommandParameter);

            Assert.Empty(_dialogs.Messages);
            Assert.Empty(SeriesMembers(collectionId));
        });
    }

    [Fact]
    public void RuleMatchedSeries_CannotBeRemoved()
    {
        WithThemeAndTokens(() =>
        {
            var (saga, _) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites");
            AddSeriesRule(collectionId, "Saga");
            var vm = NewVm();
            vm.Granularity = LibraryContentGranularity.Series;
            vm.SelectCollectionById(collectionId);
            var card = Assert.Single(vm.VisibleSeriesCards);

            var entry = Menu(vm, card).Single(e => e.Header == "Matched by this collection's rule");
            Assert.False(entry.IsEnabled);

            vm.ToggleSeriesSelection(card, false);
            Run(vm.DeleteCurrentSelectionCommand, null);

            Assert.Equal("Nothing removed", Assert.Single(_toasts).Title);
            using var context = PaperbunkrDb.CreateContext();
            Assert.NotNull(context.Series.Find(saga));
            Assert.Equal(3, context.Issues.Count());
        });
    }

    [Theory]
    [InlineData(LibraryContentGranularity.Series)]
    [InlineData(LibraryContentGranularity.Issue)]
    public void Delete_InAnOpenCollection_NeverDeletesFiles(LibraryContentGranularity granularity)
    {
        WithThemeAndTokens(() =>
        {
            var (saga, ids) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites", series: new[] { saga });
            var vm = NewVm();
            vm.Granularity = granularity;
            vm.SelectCollectionById(collectionId);

            Run(vm.DeleteCurrentSelectionCommand, null);
            Assert.Equal(new[] { saga }, SeriesMembers(collectionId));

            vm.SelectAllVisibleCommand.Execute(null);
            Run(vm.DeleteCurrentSelectionCommand, null);

            Assert.Empty(SeriesMembers(collectionId));
            using var context = PaperbunkrDb.CreateContext();
            Assert.Equal(ids.Length, context.Issues.Count());
            Assert.Equal(ids.Length, Directory.GetFiles(_files).Length);
        });
    }

    [Fact]
    public void MixedGrid_SelectionDrivesTheBar_AndClearsWhenTheCollectionChanges()
    {
        WithThemeAndTokens(() =>
        {
            var (_, ids) = SeedSeries("Saga");
            int book = SeedBook("Dune");
            int first = SeedCollection("Favourites", issues: ids, books: new[] { book });
            int second = SeedCollection("Other", issues: ids);
            var vm = NewVm();
            vm.SelectCollectionById(first);
            Assert.True(vm.IsCollectionView);

            vm.SelectAllVisibleCommand.Execute(null);

            Assert.Equal(4, vm.MemberSelectionCount);
            Assert.True(vm.HasAnySelection);
            Assert.Equal("4 selected", vm.SelectionCountLabel);
            Assert.Equal(new[] { "Remove from collection" }, vm.BarLeadingItems.Select(i => i.Label));
            Assert.Equal(new[] { "Clear selection" }, vm.BarTrailingItems.Select(i => i.Label));

            vm.LoadFromDatabase();
            Assert.Equal(4, vm.MemberSelectionCount);
            Assert.All(vm.CollectionTiles, t => Assert.True(t.IsSelected));

            vm.SelectCollectionById(second);
            Assert.Equal(0, vm.MemberSelectionCount);
            Assert.All(vm.CollectionTiles, t => Assert.False(t.IsSelected));

            vm.ToggleMemberSelection(vm.CollectionTiles[0], false);
            vm.ClearAnySelectionCommand.Execute(null);
            Assert.False(vm.HasAnySelection);
        });
    }

    [Fact]
    public void TileMenu_CountsTheSelection()
    {
        WithThemeAndTokens(() =>
        {
            var (_, ids) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites", issues: ids);
            var vm = NewVm();
            vm.SelectCollectionById(collectionId);

            Assert.Contains(Menu(vm, vm.CollectionTiles[0]), e => e.Header == "Remove from Favourites");

            vm.ToggleMemberSelection(vm.CollectionTiles[1], false);
            Assert.Contains(Menu(vm, vm.CollectionTiles[0]), e => e.Header == "Remove 2 from Favourites");
        });
    }

    [Fact]
    public void AddToCollection_TicksTheHolder_AndChoosingItRemoves()
    {
        WithThemeAndTokens(() =>
        {
            var (_, ids) = SeedSeries("Saga");
            int holding = SeedCollection("Holding", issues: new[] { ids[0] });
            SeedCollection("Empty");
            var vm = NewVm();
            vm.Granularity = LibraryContentGranularity.Issue;
            var row = vm.VisibleIssueRows.First(r => r.Id == ids[0]);

            var menu = Menu(vm, row);
            Assert.True(CollectionTick(menu, "Holding")!.IsChecked);
            Assert.False(CollectionTick(menu, "Empty")!.IsChecked);
            var preview = new LibraryContextMenuBuilder(vm).BuildPreviewCollectionMenu(row);
            Assert.True(CollectionTick(preview, "Holding")!.IsChecked);

            var tick = CollectionTick(menu, "Holding")!;
            Run(tick.Command!, tick.CommandParameter);

            Assert.Empty(IssueMembers(holding));
            Assert.False(CollectionTick(Menu(vm, row), "Holding")!.IsChecked);
        });
    }

    [Fact]
    public void AddToCollection_IsNotTickedWhenOnlyPartOfTheSelectionIsIn()
    {
        WithThemeAndTokens(() =>
        {
            var (_, ids) = SeedSeries("Saga");
            SeedCollection("Holding", issues: new[] { ids[0] });
            var vm = NewVm();
            vm.Granularity = LibraryContentGranularity.Issue;
            var rows = vm.VisibleIssueRows;
            vm.ToggleIssueSelection(rows.First(r => r.Id == ids[0]), false);
            vm.ToggleIssueSelection(rows.First(r => r.Id == ids[1]), false);

            Assert.False(CollectionTick(Menu(vm, rows.First(r => r.Id == ids[0])), "Holding")!.IsChecked);
        });
    }

    [Fact]
    public void Books_TickToggleCoversTheSelection()
    {
        WithThemeAndTokens(() =>
        {
            int dune = SeedBook("Dune");
            int emma = SeedBook("Emma");
            int collectionId = SeedCollection("Shelf", books: new[] { dune });
            var vm = new BooksScreenViewModel(_ => { }, _ => { }, _ => { }, _ => { }, _ => { }, () => { })
            {
                Dialogs = _dialogs,
                ShowToastRequest = _toasts.Add,
            };
            var cards = vm.Books.Count > 0 ? vm.Books.ToList() : vm.Groups.SelectMany(g => g.Items).ToList();
            var duneCard = cards.Single(c => c.BookId == dune);
            vm.ToggleBookSelection(duneCard, false);
            vm.ToggleBookSelection(cards.Single(c => c.BookId == emma), false);

            var add = CollectionTick(Menu(vm, duneCard), "Shelf")!;
            Assert.False(add.IsChecked);
            Run(add.Command!, add.CommandParameter);

            var remove = CollectionTick(Menu(vm, duneCard), "Shelf")!;
            Assert.True(remove.IsChecked);
            Run(remove.Command!, remove.CommandParameter);

            Assert.Contains("Remove 2 items from “Shelf”?", Assert.Single(_dialogs.Messages));
            using var context = PaperbunkrDb.CreateContext();
            Assert.Empty(context.CollectionItems.Where(ci => ci.CollectionId == collectionId));
            Assert.Equal(2, context.Books.Count());
        });
    }

    private static void SaveRender(Window window, string name)
    {
        string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(outDir))
        {
            return;
        }

        Directory.CreateDirectory(outDir);
        var bitmap = new RenderTargetBitmap(new PixelSize((int)window.Width, (int)window.Height));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(outDir, $"{name}.png"), PngBitmapEncoderOptions.Default);
    }

    [Fact]
    public void RealWindow_CtrlClickSelectsATile_AndDeleteRemovesIt()
    {
        WithThemeAndTokens(() =>
        {
            using var styles = AppStyles();
            using var tokens = AppResources();
            var (_, ids) = SeedSeries("Saga");
            int collectionId = SeedCollection("Favourites", issues: ids);
            var vm = NewVm();
            vm.SelectCollectionById(collectionId);
            var screen = new LibraryScreen { DataContext = vm };
            var input = ReaderTestInput.Create();
            screen.InputService = input;
            var window = new Window { Content = screen, Width = 1366, Height = 768 };
            InputHost.Attach(window, input);
            window.Show();
            RunLayout(window);

            var button = screen.GetVisualDescendants().OfType<Button>()
                .First(b => b.Classes.Contains("card") && b.IsEffectivelyVisible && b.DataContext is LibraryTile t && t.TargetId == ids[1]);
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 3), window)!.Value;
            window.MouseDown(point, MouseButton.Left, RawInputModifiers.Control);
            window.MouseUp(point, MouseButton.Left, RawInputModifiers.Control);
            RunLayout(window);

            Assert.Equal(1, vm.MemberSelectionCount);
            Assert.Contains("selected", button.Classes);
            Assert.True(button.IsFocused);
            var bar = screen.GetVisualDescendants().OfType<SelectionActionBar>().Single();
            Assert.True(bar.IsEffectivelyVisible);
            var box = button.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Classes.Contains("tileSelect"));
            Assert.True(box.IsChecked);
            Assert.Equal(1d, box.Opacity);
            SaveRender(window, "collection-selection");

            window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            RunLayout(window);
            TestDispatcher.Drain();

            Assert.Equal(new[] { ids[0], ids[2] }, IssueMembers(collectionId));
            Assert.Equal(3, Directory.GetFiles(_files).Length);
            window.Close();
        });
    }
}
