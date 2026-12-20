using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.VisualTree;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests.BooksRedesign;

[Collection(nameof(AvaloniaTestCollection))]
public class BookReaderStripTests : IDisposable
{
    private readonly string? _originalOverride = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_strip_{Guid.NewGuid():N}.db");
    private readonly string _epubPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_reader_strip_{Guid.NewGuid():N}.epub");
    private readonly int _bookId;

    public BookReaderStripTests()
    {
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        EpubFixture.Create(_epubPath);
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        var book = new Book { Title = "Strips", FilePath = _epubPath, Format = BookFormat.Epub, AddedTime = DateTime.UtcNow };
        context.Books.Add(book);
        context.SaveChanges();
        _bookId = book.Id;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalOverride;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_dbPath);
            File.Delete(_epubPath);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Contents_CarryChapterStateAndPreviewForTheScrubber()
    {
        var vm = new BookReaderScreenViewModel(() => { });
        vm.LoadBook(_bookId);

        Assert.NotEmpty(vm.TableOfContents);
        Assert.True(vm.TableOfContents[0].IsCurrent);
        Assert.Equal("Chapter 1", vm.TableOfContents[0].NumberLabel);
        Assert.All(vm.TableOfContents.Skip(1), c => Assert.True(c.IsUnread));
    }

    [Fact]
    public void Strips_ShowIconActionsAndOneScrubberSegmentPerChapter()
    {
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            using var styles = AppStyles();
            var vm = new BookReaderScreenViewModel(() => { });
            vm.LoadBook(_bookId);
            var screen = new BookReaderScreen { DataContext = vm };
            var window = new Window { Content = screen, Width = 1302, Height = 768 };
            window.Show();
            RunLayout(window);

            var names = screen.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)
                .Select(AutomationProperties.GetName).ToList();
            foreach (string name in new[] { "Back", "Search this book", "Toggle bookmark", "Contents", "Notes", "Text and theme", "Read aloud",
                         "More reader actions", "Previous chapter", "Previous page", "Next page", "Next chapter" })
            {
                Assert.Contains(name, names);
            }

            var scrubber = screen.FindControl<ItemsControl>("ChapterScrubber")!;
            Assert.Equal(vm.TableOfContents.Count, scrubber.GetVisualDescendants().OfType<Button>().Count());
            Assert.True(scrubber.Bounds.Width > 400);

            string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            if (!string.IsNullOrEmpty(outDir))
            {
                using var bitmap = new RenderTargetBitmap(new PixelSize(1302, 768));
                bitmap.Render(window);
                bitmap.Save(Path.Combine(outDir, "reader-strips.png"), PngBitmapEncoderOptions.Default);
            }

            window.Close();
        });
    }
}
