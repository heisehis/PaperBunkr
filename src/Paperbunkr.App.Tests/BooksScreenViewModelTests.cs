using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class BooksScreenViewModelTests : IDisposable
{
    [Fact]
    public void BuiltInShelves_AreAvailableWithoutOpeningMenu_AndToggleOff()
    {
        var vm = CreateViewModel();

        Assert.Contains(vm.BuiltInShelves, shelf => shelf.Name == "Favorites");
        var favorite = vm.BuiltInShelves.Single(shelf => shelf.Name == "Favorites");
        vm.SelectShelfCommand.Execute(favorite);
        Assert.True(vm.HasActiveShelf);
        vm.SelectShelfCommand.Execute(favorite);
        Assert.False(vm.HasActiveShelf);
    }
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public BooksScreenViewModelTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_books_vm_test_{Guid.NewGuid():N}.db");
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

    private static BooksScreenViewModel CreateViewModel(Action<int>? goBookDetail = null,
        Action<int>? goBookSeriesDetail = null, Action<int>? goEditBook = null,
        Action<IReadOnlyList<int>>? goBulkEdit = null, Action<int>? goEditSeries = null,
        Action? goLibrarySettings = null) =>
        new(goBookDetail ?? (_ => { }), goBookSeriesDetail ?? (_ => { }), goEditBook ?? (_ => { }),
            goBulkEdit ?? (_ => { }), goEditSeries ?? (_ => { }), goLibrarySettings ?? (() => { }));

    private static int AddBook(string title, BookFormat format = BookFormat.Epub, string? filePath = null)
    {
        using var context = PaperbunkrDb.CreateContext();
        var book = new Book { Title = title, Format = format, FilePath = filePath ?? $@"C:\books\{title}.epub" };
        context.Books.Add(book);
        context.SaveChanges();
        return book.Id;
    }

    private static int SeedBook(string title, string? author = null, string? series = null,
        DateTime? added = null, DateTime? lastOpened = null)
    {
        using var context = PaperbunkrDb.CreateContext();
        int? seriesId = null;
        if (series is not null)
        {
            var bs = context.BookSeries.FirstOrDefault(s => s.Name == series) ?? new BookSeries { Name = series };
            if (bs.Id == 0) { context.BookSeries.Add(bs); context.SaveChanges(); }
            seriesId = bs.Id;
        }

        var book = new Book
        {
            Title = title,
            Author = author,
            BookSeriesId = seriesId,
            Format = BookFormat.Epub,
            FilePath = $@"C:\books\{title}.epub",
            AddedTime = added ?? DateTime.UtcNow,
            LastOpenedTime = lastOpened,
        };
        context.Books.Add(book);
        context.SaveChanges();
        return book.Id;
    }

    private static void SeedAppSettings(Action<Paperbunkr.Data.Entities.AppSettings> configure)
    {
        using var context = PaperbunkrDb.CreateContext();
        configure(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    [Fact]
    public void LoadFromDatabase_LoadsBooks_IgnoresBookFolders()
    {
        AddBook("Dune");
        AddBook("Hyperion");
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.BookFolders.Add(new BookFolder { Path = @"D:\Novels" });
            context.SaveChanges();
        }

        var vm = CreateViewModel();
        vm.LoadFromDatabase();

        Assert.True(vm.HasBooks);
        Assert.Equal(2, vm.Books.Count);
    }

    [Fact]
    public void PreviewPanel_OpensBookAndRetainsItAfterRating()
    {
        int id = AddBook("Preview book");
        int opened = 0;
        var vm = CreateViewModel(goBookDetail: bookId => opened = bookId);

        vm.ShowBookPreviewCommand.Execute(vm.Books.Single());
        vm.PreviewRating = 4;
        vm.OpenPreviewBookCommand.Execute(null);

        Assert.True(vm.IsPreviewOpen);
        Assert.Equal(id, vm.PreviewBook?.BookId);
        Assert.Equal(4, vm.PreviewRating);
        Assert.Equal(id, opened);
        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(4, context.Books.Single(book => book.Id == id).Rating);
    }

    [Fact]
    public void PlayEntranceAnimation_TrueAfterLoad_AndAfterSearchQueryChange()
    {
        AddBook("Dune");
        var vm = CreateViewModel();

        vm.LoadFromDatabase();
        Assert.True(vm.PlayEntranceAnimation);

        vm.PlayEntranceAnimation = false;
        vm.SearchQuery = "dune";
        Assert.True(vm.PlayEntranceAnimation);
    }

    [Fact]
    public void CardClick_WithNoSelection_InvokesBookDetailCallback_WithId()
    {
        int? captured = null;
        int id = AddBook("Neuromancer", BookFormat.Pdf);
        var vm = CreateViewModel(goBookDetail: bookId => captured = bookId);
        vm.LoadFromDatabase();

        vm.CardClickCommand.Execute(vm.Books.Single(b => b.BookId == id));

        Assert.Equal(id, captured);
    }

    [Fact]
    public void CardClick_WhileInSelectionMode_TogglesInsteadOfNavigating()
    {
        int? navigated = null;
        int a = AddBook("A");
        int b = AddBook("B");
        var vm = CreateViewModel(goBookDetail: id => navigated = id);
        vm.LoadFromDatabase();
        var cardA = vm.Books.Single(c => c.BookId == a);
        var cardB = vm.Books.Single(c => c.BookId == b);

        vm.ToggleBookSelectionCheckboxCommand.Execute(cardA);
        vm.CardClickCommand.Execute(cardB);

        Assert.Null(navigated);
        Assert.Equal(new[] { a, b }, vm.Selection.SelectedIds.OrderBy(x => x));
        Assert.True(cardB.IsSelected);
    }

    [Fact]
    public void Selection_Toggle_Clear_And_SurvivesResort()
    {
        int a = AddBook("Alpha");
        int b = AddBook("Bravo");
        var vm = CreateViewModel();
        vm.LoadFromDatabase();

        vm.ToggleBookSelectionCheckboxCommand.Execute(vm.Books.Single(c => c.BookId == a));
        vm.ToggleBookSelectionCheckboxCommand.Execute(vm.Books.Single(c => c.BookId == b));
        Assert.True(vm.HasSelection);
        Assert.Equal(2, vm.SelectionCount);

        vm.SortDirection = SortDirection.Descending;
        Assert.Equal(2, vm.SelectionCount);
        Assert.All(vm.Books, c => Assert.True(c.IsSelected));

        vm.ClearSelectionCommand.Execute(null);
        Assert.False(vm.HasSelection);
        Assert.All(vm.Books, c => Assert.False(c.IsSelected));
    }

    [Fact]
    public void ToggleBookSelection_ShiftHeld_SelectsContiguousRange()
    {
        int a = AddBook("Alpha");
        int b = AddBook("Bravo");
        int c = AddBook("Charlie");
        var vm = CreateViewModel();
        vm.LoadFromDatabase();

        vm.ToggleBookSelection(vm.Books.Single(x => x.BookId == a), isShiftHeld: false);
        vm.ToggleBookSelection(vm.Books.Single(x => x.BookId == c), isShiftHeld: true);

        Assert.Equal(3, vm.SelectionCount);
        Assert.All(vm.Books, card => Assert.True(card.IsSelected));
    }

    [Fact]
    public void Selection_ClearedByDatabaseReload()
    {
        int a = AddBook("A");
        var vm = CreateViewModel();
        vm.LoadFromDatabase();
        vm.ToggleBookSelectionCheckboxCommand.Execute(vm.Books.Single(c => c.BookId == a));
        Assert.True(vm.HasSelection);

        vm.LoadFromDatabase();

        Assert.False(vm.HasSelection);
    }

    [Fact]
    public void EditSelection_InvokesBulkCallback_WithSelectedIds()
    {
        IReadOnlyList<int>? captured = null;
        int a = AddBook("A");
        int b = AddBook("B");
        AddBook("C");
        var vm = CreateViewModel(goBulkEdit: ids => captured = ids);
        vm.LoadFromDatabase();
        vm.ToggleBookSelectionCheckboxCommand.Execute(vm.Books.Single(c => c.BookId == a));
        vm.ToggleBookSelectionCheckboxCommand.Execute(vm.Books.Single(c => c.BookId == b));

        vm.EditSelectionCommand.Execute(null);

        Assert.NotNull(captured);
        Assert.Equal(new[] { a, b }, captured!.OrderBy(x => x));
    }

    [Fact]
    public void EditSeries_InvokesCallback_ForRealIdOnly()
    {
        int? captured = null;
        var vm = CreateViewModel(goEditSeries: id => captured = id);

        vm.EditSeriesCommand.Execute(null);
        Assert.Null(captured);

        vm.EditSeriesCommand.Execute(42);
        Assert.Equal(42, captured);
    }

    [Fact]
    public void EditBook_InvokesEditCallback_WithId()
    {
        int? captured = null;
        int id = AddBook("Editable");
        var vm = CreateViewModel(goEditBook: bookId => captured = bookId);
        vm.LoadFromDatabase();

        vm.EditBookCommand.Execute(id);

        Assert.Equal(id, captured);
    }

    [Fact]
    public void OpenSeries_InvokesSeriesDetailCallback_ForRealSeriesHeaderOnly()
    {
        int? captured = null;
        SeedBook("Dune", series: "Dune Chronicles");
        SeedBook("Foundation");
        var vm = CreateViewModel(goBookSeriesDetail: seriesId => captured = seriesId);
        vm.GroupField = BooksGroupField.Series;

        var seriesGroup = vm.Groups.Single(g => g.Header == "Dune Chronicles");
        var standaloneGroup = vm.Groups.Single(g => g.Header == "Standalone");
        Assert.NotNull(seriesGroup.BookSeriesId);
        Assert.Null(standaloneGroup.BookSeriesId);

        vm.OpenSeriesCommand.Execute(seriesGroup.BookSeriesId);
        Assert.Equal(seriesGroup.BookSeriesId, captured);

        captured = null;
        vm.OpenSeriesCommand.Execute(standaloneGroup.BookSeriesId);
        Assert.Null(captured);
    }

    [Fact]
    public void OpenLibrarySettings_InvokesCallback()
    {
        bool called = false;
        var vm = CreateViewModel(goLibrarySettings: () => called = true);

        vm.OpenLibrarySettingsCommand.Execute(null);

        Assert.True(called);
    }

    [Fact]
    public void DeleteBook_RemovesRowAndReloads()
    {
        int id = AddBook("Snow Crash");
        var vm = CreateViewModel();
        vm.LoadFromDatabase();

        vm.DeleteBookCommand.Execute(id);

        Assert.False(vm.HasBooks);
        using var context = PaperbunkrDb.CreateContext();
        Assert.Empty(context.Books);
    }

    [Fact]
    public void Search_FiltersByTitleAuthorOrSeries()
    {
        SeedBook("Dune", author: "Frank Herbert", series: "Dune Chronicles");
        SeedBook("Neuromancer", author: "William Gibson");
        SeedBook("Hyperion", author: "Dan Simmons", series: "Hyperion Cantos");

        var vm = CreateViewModel();
        vm.LoadFromDatabase();

        vm.SearchQuery = "gibson";
        Assert.Equal(new[] { "Neuromancer" }, vm.Books.Select(b => b.Title));

        vm.SearchQuery = "cantos";
        Assert.Equal(new[] { "Hyperion" }, vm.Books.Select(b => b.Title));

        vm.SearchQuery = "";
        Assert.Equal(3, vm.Books.Count);
    }

    [Fact]
    public void Sort_ByField_AndDirection_OrdersBooks()
    {
        SeedBook("Banana", author: "Zed", added: new DateTime(2024, 1, 1), lastOpened: new DateTime(2024, 6, 1));
        SeedBook("Apple", author: "Amy", added: new DateTime(2024, 3, 1), lastOpened: new DateTime(2024, 5, 1));

        var vm = CreateViewModel();
        vm.LoadFromDatabase();

        vm.SortField = BooksSortField.Title;
        vm.SortDirection = SortDirection.Ascending;
        Assert.Equal(new[] { "Apple", "Banana" }, vm.Books.Select(b => b.Title));

        vm.SortDirection = SortDirection.Descending;
        Assert.Equal(new[] { "Banana", "Apple" }, vm.Books.Select(b => b.Title));

        vm.SortField = BooksSortField.Author;
        vm.SortDirection = SortDirection.Ascending;
        Assert.Equal(new[] { "Apple", "Banana" }, vm.Books.Select(b => b.Title));

        vm.SortField = BooksSortField.RecentlyAdded;
        vm.SortDirection = SortDirection.Descending;
        Assert.Equal(new[] { "Apple", "Banana" }, vm.Books.Select(b => b.Title));

        vm.SortField = BooksSortField.LastOpened;
        vm.SortDirection = SortDirection.Descending;
        Assert.Equal(new[] { "Banana", "Apple" }, vm.Books.Select(b => b.Title));
    }

    [Fact]
    public void GroupBySeries_PutsNoSeriesBooksInStandalone_SortedLast()
    {
        SeedBook("Loner");
        SeedBook("Hyperion", series: "Hyperion Cantos");

        var vm = CreateViewModel();
        vm.LoadFromDatabase();
        vm.GroupField = BooksGroupField.Series;

        Assert.Equal(new[] { "Hyperion Cantos", "Standalone" }, vm.Groups.Select(g => g.Header));
        Assert.Equal("Loner", vm.Groups.Single(g => g.Header == "Standalone").Items.Single().Title);
    }

    [Fact]
    public void GroupByAuthor_PutsBlankAuthorInUnknownAuthor_SortedLast()
    {
        SeedBook("Anonymous Work");
        SeedBook("Known Work", author: "Ada");

        var vm = CreateViewModel();
        vm.LoadFromDatabase();
        vm.GroupField = BooksGroupField.Author;

        Assert.Equal(new[] { "Ada", "Unknown author" }, vm.Groups.Select(g => g.Header));
    }

    [Fact]
    public void SortGroupDirection_PersistToAppSettings_SearchDoesNot()
    {
        var vm = CreateViewModel();
        vm.SortField = BooksSortField.Author;
        vm.SortDirection = SortDirection.Descending;
        vm.GroupField = BooksGroupField.Series;
        vm.SearchQuery = "temp";

        var settings = ReadAppSettings();
        Assert.Equal(BooksSortField.Author, settings.BooksSortField);
        Assert.Equal(SortDirection.Descending, settings.BooksSortDirection);
        Assert.Equal(BooksGroupField.Series, settings.BooksGroupField);

        var reloaded = CreateViewModel();
        Assert.Equal(BooksSortField.Author, reloaded.SortField);
        Assert.Equal(BooksGroupField.Series, reloaded.GroupField);
        Assert.Equal("", reloaded.SearchQuery);
    }

    [Fact]
    public void SeededAppSettings_AreReflectedOnConstruction()
    {
        SeedAppSettings(s =>
        {
            s.BooksSortField = BooksSortField.LastOpened;
            s.BooksGroupField = BooksGroupField.Author;
        });

        var vm = CreateViewModel();

        Assert.Equal(BooksSortField.LastOpened, vm.SortField);
        Assert.Equal(BooksGroupField.Author, vm.GroupField);
        Assert.True(vm.IsGrouped);
    }

    [Fact]
    public void EmptyStates_ShowEmptyLibrary_VersusShowNoMatches()
    {
        var vm = CreateViewModel();
        Assert.True(vm.ShowEmptyLibrary);
        Assert.False(vm.ShowNoMatches);

        SeedBook("Dune");
        vm.LoadFromDatabase();
        Assert.False(vm.ShowEmptyLibrary);

        vm.SearchQuery = "nothing matches this";
        Assert.False(vm.ShowEmptyLibrary);
        Assert.True(vm.ShowNoMatches);
        Assert.False(vm.HasBooks);
    }

    private static Paperbunkr.Data.Entities.AppSettings ReadAppSettings()
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.GetOrCreateAppSettings();
    }
}
