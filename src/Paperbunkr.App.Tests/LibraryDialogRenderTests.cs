using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class LibraryDialogRenderTests : IDisposable
{
    private readonly string? _originalDbPathOverride;
    private readonly string _dbPath;

    public LibraryDialogRenderTests()
    {
        _originalDbPathOverride = PaperbunkrDbContext.DatabasePathOverride;
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_librarydialogrender_{Guid.NewGuid():N}.db");
        PaperbunkrDbContext.DatabasePathOverride = _dbPath;
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        foreach (string name in new[] { "Saga", "Saga (2012)" })
        {
            context.Series.Add(new Series { Name = name, ContentType = ContentType.Comic, ReadingMode = ReadingMode.LeftToRight, Status = SeriesStatus.Unknown });
        }

        context.SaveChanges();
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

    [Fact]
    public void LibraryDialogs_Render()
    {
        string? outDir = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        foreach (string theme in new[] { "default", "daylight" })
        {
            Theming.FoundationStyleTests.WithFoundation(theme, () =>
            {
                using var styles = AppStyles();
                var library = new LibraryScreenViewModel(
                    goDetail: _ => { },
                    goReaderForIssue: _ => { },
                    goToNewIssueProperties: (_, _, _) => { },
                    promptForName: (_, cb) => cb("Weekly pull"));
                library.ListLayouts.SaveLayoutAsCommand.Execute(null);
                TestDispatcher.Drain();

                var options = library.CreateListOptions(() => { });
                var merge = new MergeSeriesScreenViewModel(() => { }, (_, _) => { });
                using (var context = PaperbunkrDb.CreateContext())
                {
                    merge.Load(context.Series.Select(s => s.Id).ToList());
                }

                var paste = new PasteDataScreenViewModel(() => { }, (_, _) => { });
                paste.Load(new[] { 1 }, new MetadataClipboardContent("Saga #54", new Dictionary<string, string?> { ["Writer"] = "Brian K. Vaughan", ["Title"] = null }));
                var name = new WorkspaceNameViewModel(() => { });

                var dialogs = new (string Key, Control View)[]
                {
                    ("listoptions", new ListOptionsOverlay { DataContext = options }),
                    ("editlayouts", new EditLayoutsOverlay { DataContext = library.ListLayouts }),
                    ("merge", new MergeSeriesOverlay { DataContext = merge }),
                    ("paste", new PasteDataOverlay { DataContext = paste }),
                    ("name", new WorkspaceNameOverlay { DataContext = name }),
                };

                foreach (var (key, view) in dialogs)
                {
                    var window = new Window
                    {
                        Content = view,
                        Width = 700,
                        Height = 700,
                        RequestedThemeVariant = theme == "daylight" ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark,
                    };
                    window.Show();
                    RunLayout(window);
                    Assert.True(view.Bounds.Height > 0);
                    if (!string.IsNullOrEmpty(outDir))
                    {
                        Directory.CreateDirectory(outDir);
                        using var bitmap = new RenderTargetBitmap(new PixelSize(700, 700));
                        bitmap.Render(window);
                        bitmap.Save(Path.Combine(outDir, $"libdialog-{theme}-{key}.png"), PngBitmapEncoderOptions.Default);
                    }

                    window.Close();
                }
            });
        }
    }
}
