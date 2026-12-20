using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.App.Models;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class BulkEditorRenderTests : IDisposable
{
    private readonly string? _originalDb;
    private readonly string? _originalRoot;
    private readonly string _root;
    private readonly CoverCacheTestRedirect _covers;

    public BulkEditorRenderTests()
    {
        _originalDb = PaperbunkrDbContext.DatabasePathOverride;
        _originalRoot = AppDataPaths.RootOverride;
        _root = Path.Combine(Path.GetTempPath(), $"pb_probe_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        AppDataPaths.RootOverride = _root;
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_root, "paperbunkr.db");
        _covers = new CoverCacheTestRedirect();
        using var context = PaperbunkrDb.CreateContext();
        context.Database.EnsureCreated();
        var series = new Series { Name = "Probe series" };
        context.Add(new Issue { Series = series, Number = "1", FilePath = "probe-1.cbz" });
        context.SaveChanges();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _originalDb;
        AppDataPaths.RootOverride = _originalRoot;
        _covers.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private static void Snap(Window window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        using var bitmap = new RenderTargetBitmap(new PixelSize(1366, 768));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
    }

    [Fact]
    public void TheIssueEditor_CountsChanges_Filters_AndFitsTheScreen()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                int[] ids;
                using (var context = PaperbunkrDb.CreateContext())
                {
                    context.Add(new Issue { Series = context.Series.First(), Number = "2", FilePath = "probe-2.cbz" });
                    context.SaveChanges();
                    ids = context.Issues.Select(i => i.Id).ToArray();
                }

                var vm = new BulkIssuePropertiesScreenViewModel(() => { });
                vm.Load(ids);
                var view = new BulkIssuePropertiesScreen { DataContext = vm };
                var window = new Window { Width = 1366, Height = 768, Content = new Grid { Children = { view } } };
                window.Show();
                RunLayout(window);
                TestDispatcher.Drain();
                RunLayout(window);

                Assert.Equal(0, vm.ChangeCount);
                Assert.False(vm.HasChanges);
                Assert.Equal("Apply", vm.ApplyLabel);
                var apply = window.GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "BulkIssuePropertiesApply");
                Assert.False(apply.IsEnabled);
                Snap(window, "bulk-issues-1-empty.png");

                var publisher = vm.MainFields.First(f => f.Label == "Publisher");
                publisher.Value = "Marvel";
                var year = vm.MainFields.First(f => f.Label == "Year");
                year.Value = "2026";
                RunLayout(window);
                TestDispatcher.Drain();
                RunLayout(window);

                Assert.Equal(2, vm.ChangeCount);
                Assert.Equal("Apply 2 changes", vm.ApplyLabel);
                Assert.Equal("2 fields will change", vm.ChangeText);
                Assert.True(apply.IsEnabled);
                Snap(window, "bulk-issues-2-staged.png");

                vm.ShowGroupCommand.Execute("artists");
                RunLayout(window);
                Assert.True(vm.IsArtistsTab);
                Assert.False(vm.ShowMainGroup);
                Snap(window, "bulk-issues-3-artists.png");

                vm.FieldFilter = "pub";
                RunLayout(window);
                TestDispatcher.Drain();
                RunLayout(window);
                Assert.True(vm.IsFiltering);
                Assert.True(vm.MainFields.First(f => f.Label == "Publisher").IsRowShown);
                Assert.False(vm.MainFields.First(f => f.Label == "Year").IsRowShown);
                Snap(window, "bulk-issues-4-filter.png");

                Assert.True(vm.ShowMainGroup);
                Assert.False(vm.ShowArtistsGroup);
                Assert.False(vm.ShowPlotGroup);

                vm.FieldFilter = "zzzz";
                Assert.True(vm.NoFieldMatches);

                vm.ClearStagedCommand.Execute(null);
                Assert.Equal(0, vm.ChangeCount);
                window.Close();
            });
            return 0;
        });
    }

    [Fact]
    public void TheSeriesEditor_CountsChanges()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                int[] ids;
                using (var context = PaperbunkrDb.CreateContext())
                {
                    context.Add(new Series { Name = "Second series" });
                    context.SaveChanges();
                    ids = context.Series.Select(s => s.Id).ToArray();
                }

                var vm = new BulkSeriesPropertiesScreenViewModel(() => { });
                vm.Load(ids);
                var view = new BulkSeriesPropertiesScreen { DataContext = vm };
                var window = new Window { Width = 1366, Height = 768, Content = new Grid { Children = { view } } };
                window.Show();
                RunLayout(window);
                TestDispatcher.Drain();
                RunLayout(window);
                Assert.Equal("Apply", vm.ApplyLabel);
                Snap(window, "bulk-series-1-empty.png");

                vm.Fields[0].Value = "x";
                RunLayout(window);
                Assert.Equal(1, vm.ChangeCount);
                Assert.Equal("Apply 1 change", vm.ApplyLabel);
                Snap(window, "bulk-series-2-staged.png");
                window.Close();
            });
            return 0;
        });
    }
}
