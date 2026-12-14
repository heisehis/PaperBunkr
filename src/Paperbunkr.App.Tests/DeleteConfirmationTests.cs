using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class DeleteConfirmationTests : IDisposable
{
    private readonly string? _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"paperbunkr_delete_confirm_{Guid.NewGuid():N}");
    private readonly FakeDialogs _dialogs = new();

    public DeleteConfirmationTests()
    {
        Directory.CreateDirectory(_root);
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_root, "test.db");
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private sealed record Ask(string Message, string? Title, string ConfirmLabel, bool IsDestructive);

    private sealed class FakeDialogs : IDialogService
    {
        public bool Answer { get; set; } = true;

        public TaskCompletionSource<bool>? Pending { get; set; }

        public List<Ask> Asks { get; } = new();

        public Task<int> ShowAsync(ConfirmDialogRequest request) => Task.FromResult(Answer ? 0 : 1);

        public Task<bool> ConfirmAsync(string message, string? title = null, string confirmLabel = "Confirm", string cancelLabel = "Cancel", bool isDestructive = false)
        {
            Asks.Add(new Ask(message, title, confirmLabel, isDestructive));
            return Pending?.Task ?? Task.FromResult(Answer);
        }
    }

    private void SeedSeries(string name, int comics = 1)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = new Series { Name = name };
        context.Series.Add(series);
        context.SaveChanges();
        for (int i = 1; i <= comics; i++)
        {
            context.Issues.Add(new Issue { SeriesId = series.Id, Number = i.ToString(), FilePath = Path.Combine(_root, $"{name} {i}.cbz") });
        }

        context.SaveChanges();
    }

    private void SeedBook(string title, string? series = null)
    {
        using var context = PaperbunkrDb.CreateContext();
        var book = new Book { Title = title, Format = BookFormat.Epub, FilePath = Path.Combine(_root, $"{title}.epub") };
        if (series is not null)
        {
            book.BookSeries = context.BookSeries.FirstOrDefault(s => s.Name == series) ?? new BookSeries { Name = series };
        }

        context.Books.Add(book);
        context.SaveChanges();
    }

    private LibraryScreenViewModel NewLibrary(bool withDialogs = true)
    {
        var vm = new LibraryScreenViewModel(goDetail: _ => { }, goReaderForIssue: _ => { }, goToNewIssueProperties: (_, _, _) => { });
        if (withDialogs)
        {
            vm.Dialogs = _dialogs;
        }

        return vm;
    }

    private BooksScreenViewModel NewBooks(bool withDialogs = true)
    {
        var vm = new BooksScreenViewModel(_ => { }, _ => { }, _ => { }, _ => { }, _ => { }, () => { });
        if (withDialogs)
        {
            vm.Dialogs = _dialogs;
        }

        vm.LoadFromDatabase();
        return vm;
    }

    private static void SelectIssues(LibraryScreenViewModel vm, int count)
    {
        for (int i = 0; i < count; i++)
        {
            vm.ToggleIssueSelection(vm.IssueList.Rows[i], isShiftHeld: false);
        }
    }

    private static void SelectAllBooks(BooksScreenViewModel vm)
    {
        foreach (var card in vm.Books.ToList())
        {
            vm.ToggleBookSelectionCheckboxCommand.Execute(card);
        }
    }

    private static int IssueCount()
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Issues.Count();
    }

    private static int BookCount()
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Books.Count();
    }

    [Fact]
    public async Task Library_Confirmed_RemovesTheSelectedComics()
    {
        SeedSeries("Saga", 3);
        var vm = NewLibrary();
        SelectIssues(vm, 2);

        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        Assert.Equal(
            new Ask("Remove 2 comics from the library and move their files to the Recycle Bin?", "Delete comics", "Move to Recycle Bin", true),
            Assert.Single(_dialogs.Asks));
        Assert.Equal(1, IssueCount());
        Assert.Equal(0, vm.SelectionCount);
    }

    [Fact]
    public async Task Library_Cancelled_KeepsTheComicsAndTheSelection()
    {
        SeedSeries("Saga", 2);
        var vm = NewLibrary();
        SelectIssues(vm, 1);
        _dialogs.Answer = false;

        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        var ask = Assert.Single(_dialogs.Asks);
        Assert.Equal("Remove 1 comic from the library and move its file to the Recycle Bin?", ask.Message);
        Assert.Equal("Delete comic", ask.Title);
        Assert.Equal(2, IssueCount());
        Assert.Equal(1, vm.SelectionCount);
    }

    [Theory]
    [InlineData(true, 0, 0)]
    [InlineData(false, 2, 3)]
    public async Task Library_Series_AsksWithBothCounts(bool answer, int seriesLeft, int comicsLeft)
    {
        SeedSeries("Saga", 2);
        SeedSeries("Paper Girls");
        var vm = NewLibrary();
        vm.Granularity = LibraryContentGranularity.Series;
        vm.SelectAllVisibleCommand.Execute(null);
        _dialogs.Answer = answer;

        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        var ask = Assert.Single(_dialogs.Asks);
        Assert.Equal("Remove 2 series (3 comics) from the library and move their files to the Recycle Bin?", ask.Message);
        Assert.Equal("Delete series", ask.Title);
        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(seriesLeft, context.Series.Count());
        Assert.Equal(comicsLeft, context.Issues.Count());
    }

    [Theory]
    [InlineData(LibraryContentGranularity.Issue)]
    [InlineData(LibraryContentGranularity.Series)]
    public async Task Library_WithoutADialogService_RemovesNothing(LibraryContentGranularity granularity)
    {
        SeedSeries("Saga");
        var vm = NewLibrary(withDialogs: false);
        vm.Granularity = granularity;
        vm.SelectAllVisibleCommand.Execute(null);

        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, IssueCount());
    }

    [Theory]
    [InlineData(LibraryContentGranularity.Issue)]
    [InlineData(LibraryContentGranularity.Series)]
    public async Task Library_WithNothingSelected_AsksNothing(LibraryContentGranularity granularity)
    {
        SeedSeries("Saga");
        var vm = NewLibrary();
        vm.Granularity = granularity;

        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        Assert.Empty(_dialogs.Asks);
        Assert.Equal(1, IssueCount());
    }

    [Fact]
    public async Task Library_DeletePressedAgainWhileAsking_ShowsOneDialog()
    {
        SeedSeries("Saga", 2);
        var vm = NewLibrary();
        SelectIssues(vm, 1);
        _dialogs.Pending = new TaskCompletionSource<bool>();

        var first = vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);
        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.Asks);
        Assert.Equal(2, IssueCount());

        _dialogs.Pending.SetResult(false);
        await first;
        _dialogs.Pending = null;
        await vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);

        Assert.Equal(2, _dialogs.Asks.Count);
        Assert.Equal(1, IssueCount());
    }

    [Fact]
    public async Task Library_RemovesWhatTheDialogCounted_WhenTheSelectionChangesMeanwhile()
    {
        SeedSeries("Saga", 3);
        var vm = NewLibrary();
        SelectIssues(vm, 1);
        int counted = vm.IssueList.Rows[0].Id;
        _dialogs.Pending = new TaskCompletionSource<bool>();

        var asking = vm.DeleteCurrentSelectionCommand.ExecuteAsync(null);
        vm.SelectAllVisibleCommand.Execute(null);
        _dialogs.Pending.SetResult(true);
        await asking;

        using var context = PaperbunkrDb.CreateContext();
        Assert.Equal(2, context.Issues.Count());
        Assert.Null(context.Issues.Find(counted));
    }

    [Fact]
    public async Task Books_Confirmed_RemovesTheSelectedBooks()
    {
        SeedBook("A", "Doomed Series");
        SeedBook("B", "Doomed Series");
        var vm = NewBooks();
        SelectAllBooks(vm);

        await vm.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(
            new Ask("Remove 2 books from the library and move their files to the Recycle Bin?", "Delete books", "Move to Recycle Bin", true),
            Assert.Single(_dialogs.Asks));
        Assert.Equal(0, BookCount());
        using var context = PaperbunkrDb.CreateContext();
        Assert.Empty(context.BookSeries);
    }

    [Fact]
    public async Task Books_Cancelled_KeepsTheBookAndTheSelection()
    {
        SeedBook("A");
        var vm = NewBooks();
        SelectAllBooks(vm);
        _dialogs.Answer = false;

        await vm.DeleteSelectionCommand.ExecuteAsync(null);
        await vm.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(2, _dialogs.Asks.Count);
        Assert.Equal("Delete book", _dialogs.Asks[0].Title);
        Assert.Equal(1, BookCount());
    }

    [Fact]
    public async Task Books_WithoutADialogService_RemovesNothing()
    {
        SeedBook("A");
        var vm = NewBooks(withDialogs: false);
        SelectAllBooks(vm);

        await vm.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, BookCount());
    }

    [Fact]
    public async Task Books_DeletePressedAgainWhileAsking_ShowsOneDialog()
    {
        SeedBook("A");
        var vm = NewBooks();
        SelectAllBooks(vm);
        _dialogs.Pending = new TaskCompletionSource<bool>();

        var first = vm.DeleteSelectionCommand.ExecuteAsync(null);
        await vm.DeleteSelectionCommand.ExecuteAsync(null);
        _dialogs.Pending.SetResult(false);
        await first;

        Assert.Single(_dialogs.Asks);
        Assert.Equal(1, BookCount());
    }
}
