using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class BookDetailContextMenuBuilderTests
{
    private static BookDetailScreenViewModel CreateViewModel() =>
        new(() => { }, (_, _, _) => { }, null, null, null);

    [Fact]
    public void Build_Bookmark_ReturnsDeleteBookmarkEntry()
    {
        var vm = CreateViewModel();
        var builder = new BookDetailContextMenuBuilder(vm);
        var bookmark = new BookBookmarkSummary { Id = 1, ChapterTitle = "Chapter 1" };

        var entries = builder.Build(bookmark);

        var entry = Assert.Single(entries!);
        Assert.Equal("Delete Bookmark", entry.Header);
        Assert.Same(vm.DeleteBookmarkCommand, entry.Command);
        Assert.Same(bookmark, entry.CommandParameter);
    }

    [Fact]
    public void Build_SeriesModeBookCard_ReturnsEditEntry()
    {
        var vm = CreateViewModel();
        var builder = new BookDetailContextMenuBuilder(vm);
        var card = new BookCardSample { BookId = 7, Title = "Book Seven" };

        var entries = builder.Build(card);

        var entry = Assert.Single(entries!);
        Assert.Equal("Edit…", entry.Header);
        Assert.Same(vm.EditBookInSeriesCommand, entry.Command);
        Assert.Same(card, entry.CommandParameter);
    }

    [Fact]
    public void Build_UnrecognizedTarget_ReturnsNull()
    {
        var builder = new BookDetailContextMenuBuilder(CreateViewModel());

        Assert.Null(builder.Build(new object()));
        Assert.Null(builder.Build(null));
    }
}
