using Avalonia.Headless;
using Avalonia.Input;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.QuickReader;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class QuickReaderWindowTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"paperbunkr_quickwindow_{Guid.NewGuid():N}");
    private readonly string? _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;

    private string Db => Path.Combine(_folder, "no-such-folder", "library.db");

    public QuickReaderWindowTests()
    {
        Directory.CreateDirectory(_folder);
        PaperbunkrDbContext.DatabasePathOverride = Db;
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDbPathOverride;
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void AFileOutsideTheLibrary_OpensTurnsAndClosesWithoutCreatingADatabase()
    {
        string path = Path.Combine(_folder, "Loose 1.cbz");
        CbzFixture.Create(path, pageCount: 4);
        var input = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
        var recent = new RecentReaderFiles(Path.Combine(_folder, "reader-recent.json"));
        var viewModel = new QuickReaderViewModel(input, recent);
        ReaderScreenTestHost.CreateScreen(viewModel.Reader);
        var window = new QuickReaderWindow(input) { DataContext = viewModel, Width = 900, Height = 700 };
        viewModel.CloseRequested += window.Close;
        window.Show();

        viewModel.Open(path);

        var reader = viewModel.Reader;
        Assert.False(reader.HasError);
        Assert.Equal(4, reader.PageCount);
        Assert.False(reader.HasAnnotations);
        Assert.False(reader.HasLibrary);
        Assert.Equal("Add to library", reader.LibraryActionLabel);

        reader.ToggleBookmarkCommand.Execute(null);
        Assert.Empty(reader.Bookmarks);

        reader.GoRightCommand.Execute(null);
        reader.ToggleFullscreenCommand.Execute(null);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(reader.IsFullscreen);
        Assert.True(window.IsVisible);

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(window.IsVisible);

        Assert.Equal(1, recent.Load().Single().Page);
        Assert.False(File.Exists(Db));
    }

    [Fact]
    public void ALibraryFile_ResumesAtItsSavedPageAndSavesProgressToTheLibrary()
    {
        string path = Path.Combine(_folder, "Kept 1.cbz");
        CbzFixture.Create(path, pageCount: 4);
        string database = Path.Combine(_folder, "real.db");
        PaperbunkrDbContext.DatabasePathOverride = database;
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={database};Pooling=False").Options;
        int issueId;
        using (var context = new PaperbunkrDbContext(options))
        {
            context.Database.Migrate();
            var settings = context.GetOrCreateAppSettings();
            settings.OpenLastPage = true;
            var issue = new Issue { Series = new Series { Name = "Kept" }, Number = "1", FilePath = path, LastPageRead = 2 };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
        }

        var input = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
        var viewModel = new QuickReaderViewModel(input, new RecentReaderFiles(Path.Combine(_folder, "reader-recent.json")));
        ReaderScreenTestHost.CreateScreen(viewModel.Reader);
        var window = new QuickReaderWindow(input) { DataContext = viewModel, Width = 900, Height = 700 };
        window.Show();

        viewModel.Open(path);

        Assert.False(viewModel.Reader.HasLibrary);
        Assert.Equal(2, viewModel.Reader.CurrentPageNumber);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!viewModel.Reader.HasLibrary && watch.Elapsed < TimeSpan.FromSeconds(60))
        {
            Thread.Sleep(20);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        Assert.True(viewModel.Reader.HasLibrary);
        Assert.Equal("Open in library", viewModel.Reader.LibraryActionLabel);
        Assert.Equal(2, viewModel.Reader.CurrentPageNumber);

        viewModel.Reader.GoRightCommand.Execute(null);
        window.Close();

        using (var context = new PaperbunkrDbContext(options))
        {
            Assert.Equal(3, context.Issues.Single(i => i.Id == issueId).LastPageRead);
        }
    }
}
