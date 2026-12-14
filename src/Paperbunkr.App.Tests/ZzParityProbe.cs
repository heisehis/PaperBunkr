using Avalonia;
using Microsoft.EntityFrameworkCore;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Covers;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ZzParityProbe : IDisposable
{
    private readonly string? _originalDb;
    private readonly string? _originalRoot;
    private readonly string _root;
    private readonly CoverCacheTestRedirect _covers;

    private static readonly (string Name, int Total, string Type, Color A, Color B)[] Catalog =
    [
        ("Night Courier", 24, "Comic", Color.Parse("#5A2A07"), Color.Parse("#F7931E")),
        ("Salt & Static", 3, "Comic", Color.Parse("#08303A"), Color.Parse("#2FA9B8")),
        ("Venom Orbit", 13, "Manga", Color.Parse("#47100E"), Color.Parse("#E5533D")),
        ("Midnight Four", 1, "Comic", Color.Parse("#11301F"), Color.Parse("#3F9F6F")),
        ("The Glass Fleet", 221, "Manhwa", Color.Parse("#2A1A45"), Color.Parse("#8F6FD6")),
        ("Iron Orchard", 4, "Comic", Color.Parse("#3A2008"), Color.Parse("#C97B2E")),
        ("Paper Saints", 33, "Comic", Color.Parse("#0E3A2A"), Color.Parse("#E9E3A1")),
        ("Hollow King", 33, "Manga", Color.Parse("#2E1A14"), Color.Parse("#D9A441")),
        ("Neon Ronin", 50, "Comic", Color.Parse("#0A2A1F"), Color.Parse("#39D98A")),
        ("Last Lantern", 36, "Comic", Color.Parse("#40170F"), Color.Parse("#E5533D")),
        ("Atlas Rising", 10, "Manga", Color.Parse("#3A2A08"), Color.Parse("#F2C94C")),
        ("Ash Garden", 3, "Manhwa", Color.Parse("#0B2F23"), Color.Parse("#E9E3A1")),
    ];

    public ZzParityProbe()
    {
        _originalDb = PaperbunkrDbContext.DatabasePathOverride;
        _originalRoot = AppDataPaths.RootOverride;
        _root = Path.Combine(Path.GetTempPath(), $"pb_parity_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        AppDataPaths.RootOverride = _root;
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_root, "paperbunkr.db");
        _covers = new CoverCacheTestRedirect();
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        int n = 0;
        var created = new List<Series>();
        foreach (var (name, total, type, _, _) in Catalog)
        {
            var series = new Series { Name = name, ContentType = Enum.Parse<ContentType>(type) };
            int count = Math.Min(total, 8);
            for (int i = 1; i <= count; i++)
            {
                var issue = new Issue { Number = i.ToString(), FilePath = $"C:\\x\\{n}-{i}.cbz", FileSize = 1000 + i, PageCount = 22, AddedTime = DateTime.UtcNow.AddMinutes(-n * 7 - i) };
                if (name == "Midnight Four" || (name is "Night Courier" or "Salt & Static" or "Paper Saints" or "Neon Ronin" && i == 1))
                {
                    issue.LastPageRead = 22;
                }

                if (name is "Night Courier" or "Salt & Static" or "Paper Saints" or "Neon Ronin" && i == 2)
                {
                    issue.LastPageRead = 3;
                    issue.OpenedTime = DateTime.UtcNow.AddHours(-n - 1);
                }

                series.Issues.Add(issue);
            }

            context.Series.Add(series);
            created.Add(series);
            n++;
        }

        context.SaveChanges();
        var shelf = new Collection { Name = "What If…", AccentColor = "#F7931E", SortOrder = 0 };
        var other = new Collection { Name = "2099", AccentColor = "#3FB8C9", SortOrder = 1 };
        context.Collections.Add(shelf);
        context.Collections.Add(other);
        context.SaveChanges();
        foreach (var s in created.Skip(1).Take(5)) context.Add(new CollectionItem { CollectionId = shelf.Id, SeriesId = s.Id, SortOrder = 0 });
        foreach (var s in created.Skip(6).Take(3)) context.Add(new CollectionItem { CollectionId = other.Id, SeriesId = s.Id, SortOrder = 0 });
        context.SaveChanges();
        WriteCovers(context);
    }

    private static void WriteCovers(PaperbunkrDbContext context)
    {
        Directory.CreateDirectory(CoverThumbnailPaths.ThumbnailDirectory);
        var lookup = Catalog.ToDictionary(c => c.Name);
        foreach (var issue in context.Issues.Include(i => i.Series).ToList())
        {
            var c = lookup[issue.Series!.Name];
            var bitmap = new RenderTargetBitmap(new PixelSize(280, 420));
            using (var dc = bitmap.CreateDrawingContext())
            {
                dc.FillRectangle(new SolidColorBrush(c.A), new Rect(0, 0, 280, 420));
                dc.DrawEllipse(new SolidColorBrush(c.B), null, new Point(140, 240), 80, 80);
                dc.FillRectangle(new SolidColorBrush(Colors.Black, 0.55), new Rect(0, 0, 280, 110));
                var text = new FormattedText(issue.Series.Name.ToUpperInvariant(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Anton"), 40, Brushes.White) { MaxTextWidth = 250 };
                dc.DrawText(text, new Point(14, 12));
            }

            bitmap.Save(Path.Combine(CoverThumbnailPaths.ThumbnailDirectory, CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize) + ".jpg"));
        }
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDb;
        AppDataPaths.RootOverride = _originalRoot;
        _covers.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private static void Settle(int ticks = 45)
    {
        for (int tick = 0; tick < ticks; tick++) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); TestDispatcher.Drain(); Thread.Sleep(15); }
    }

    private static void Snap(Window window, string name)
    {
        string folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT")!;
        Directory.CreateDirectory(folder);
        window.CaptureRenderedFrame()!.Save(Path.Combine(folder, name + ".png"));
    }

    private static void SnapPopup(Window window, string name)
    {
        string folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT")!;
        var toolbar = window.GetVisualDescendants().OfType<LibraryToolbar>().First();
        var popup = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(toolbar).OfType<Avalonia.Controls.Primitives.Popup>().FirstOrDefault(p => p.IsOpen);
        if (popup?.Child is Control child && TopLevel.GetTopLevel(child) is { } top)
        {
            top.CaptureRenderedFrame()!.Save(Path.Combine(folder, name + ".png"));
        }
    }

    [Fact]
    public void Probe()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                var previous = InputServiceLocator.Current;
                InputServiceLocator.Current = new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());
                try
                {
                    var vm = new MainViewModel();
                    var window = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
                    window.Show();
                    vm.GoLibraryCommand.Execute(null);
                    vm.Library.LoadFromDatabase();
                    vm.Library.SetGranularityCommand.Execute(LibraryContentGranularity.Series);
                    RunLayout(window);
                    TestDispatcher.Drain();
                    Settle(80);
                    RunLayout(window);
                    Snap(window, "01-default");

                    Control Card(int index) => window.GetVisualDescendants().OfType<TileCosmeticsOverlay>().Where(o => o.IsEffectivelyVisible && o.Bounds.Width > 100).Skip(index).First();
                    var overlay = Card(2);
                    var at = overlay.TranslatePoint(new Point(overlay.Bounds.Width * 0.6, overlay.Bounds.Height * 0.3), window)!.Value;
                    window.MouseMove(at, RawInputModifiers.None);
                    Settle(60);
                    Snap(window, "02-hover-card");
                    window.MouseMove(new Point(700, 740), RawInputModifiers.None);
                    Settle();

                    var lib = vm.Library;
                    foreach (var (name, toggle) in new (string, System.Windows.Input.ICommand)[] { ("03-filters", lib.ToggleFiltersCommand), ("04-view", lib.ToggleDisplayCommand), ("05-add", lib.ToggleAddMenuCommand) })
                    {
                        toggle.Execute(null);
                        Settle(30);
                        RunLayout(window);
                        SnapPopup(window, name);
                        toggle.Execute(null);
                        Settle(20);
                    }

                    lib.ShowShortcutSheetCommand.Execute(null);
                    Settle(30);
                    Snap(window, "06-help");
                    lib.CloseShortcutSheetCommand.Execute(null);
                    Settle(20);

                    lib.OpenCommandBoxCommand.Execute(null);
                    Settle(40);
                    Snap(window, "07-command-box");
                    window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                    Settle(30);

                    lib.ToggleSeriesSelection(lib.Covers[1], false);
                    lib.ToggleSeriesSelection(lib.Covers[3], false);
                    Settle(40);
                    Snap(window, "08-selection");
                    lib.ClearSelectionCommand.Execute(null);
                    Settle(20);

                    lib.ShowDetailsCommand.Execute(lib.Covers[2]);
                    Settle(50);
                    Snap(window, "09-details");
                    lib.IsLibraryPreviewPanelVisible = false;
                    Settle(30);

                    lib.SelectCollectionCommand.Execute(lib.Collections[0]);
                    Settle(60);
                    Snap(window, "10-collection");
                    lib.SelectCollectionCommand.Execute(null);
                    Settle(30);

                    var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "PosterGridScrollViewer");
                    scroll.Offset = new Vector(0, 360);
                    Settle(40);
                    Snap(window, "11-scrolled-slim-bar");
                    scroll.Offset = default;

                    lib.SetLensCommand.Execute(LibraryLens.Unread);
                    Settle(60);
                    Snap(window, "12-unread-tab");
                    lib.SetLensCommand.Execute(LibraryLens.All);
                    Settle(30);

                    lib.ToggleNewsprintCommand.Execute(null);
                    Settle(40);
                    Snap(window, "13-newsprint");
                    lib.ToggleNewsprintCommand.Execute(null);
                    Settle(30);

                    lib.SetGranularityCommand.Execute(LibraryContentGranularity.Issue);
                    Settle(60);
                    Snap(window, "14-issues");
                    window.Close();
                }
                finally { InputServiceLocator.Current = previous; }
            });
            return 0;
        });
    }
}
