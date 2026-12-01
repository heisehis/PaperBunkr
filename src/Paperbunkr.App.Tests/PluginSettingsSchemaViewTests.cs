using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class PluginSettingsSchemaViewTests : IDisposable
{
    private const string Key = "view-plugin";

    private readonly string _dbPath;
    private readonly DbContextOptions<PaperbunkrDbContext> _options;
    private readonly string _pluginsRoot;

    public PluginSettingsSchemaViewTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"paperbunkr_settingsview_test_{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        using (var context = new PaperbunkrDbContext(_options))
        {
            context.Database.EnsureCreated();
        }

        _pluginsRoot = Path.Combine(Path.GetTempPath(), $"paperbunkr_settingsview_plugins_{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_pluginsRoot, Key));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (File.Exists(_dbPath)) File.Delete(_dbPath);
            if (Directory.Exists(_pluginsRoot)) Directory.Delete(_pluginsRoot, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class FakeProtector : ISecretProtector
    {
        public bool IsAvailable => true;
        public string Protect(string plaintext) => "fake:" + plaintext;
        public string? TryUnprotect(string stored) => stored.StartsWith("fake:", StringComparison.Ordinal) ? stored["fake:".Length..] : null;
        public bool IsProtected(string stored) => stored.StartsWith("fake:", StringComparison.Ordinal);
    }

    private PaperbunkrDbContext NewContext() => new(_options);

    private const string DefaultSettings = """
        <Setting key="url" label="API URL" type="text" default="https://default.example" description="Where to sync"/>
        <Setting key="mode" label="Mode" type="choice" default="fast">
          <Choice value="fast" label="Fast"/>
          <Choice value="thorough" label="Thorough"/>
        </Setting>
        <Setting key="limit" label="Limit" type="number" default="10" min="1" max="100"/>
        <Setting key="enabled" label="Enabled" type="toggle" default="true"/>
        <Setting key="token" label="API token" type="secret"/>
        """;

    private PluginSettingsAccess Access(string settingsBody = DefaultSettings)
    {
        File.WriteAllText(Path.Combine(_pluginsRoot, Key, "plugin.xml"), $"""
            <Plugin key="{Key}" name="View Plugin">
              <Command hook="Startup" key="{Key}.startup" name="Startup" script="run.csx" />
              <Settings>
                {settingsBody}
              </Settings>
            </Plugin>
            """);
        File.WriteAllText(Path.Combine(_pluginsRoot, Key, "run.csx"), "return 1;");
        var engine = new PluginEngine();
        engine.Discover(_pluginsRoot, new TestPluginEnvironment());
        return new PluginSettingsAccess(NewContext, k => engine.SettingsSchemas.GetValueOrDefault(k), new FakeProtector());
    }

    private static Window Show(PluginSettingsAccess access)
    {
        if (!Application.Current!.Resources.ContainsKey("PbIconSizeSm"))
        {
            Application.Current.Resources["PbIconSizeSm"] = 16.0;
        }

        var vm = new PluginSettingsSchemaViewModel(Key, "View Plugin", access.SchemaFor(Key)!, access);
        var stack = new StackPanel();
        stack.Children.Add(new PluginSettingsSchemaView { DataContext = vm });
        var window = new Window { Content = stack, Width = 700, Height = 900 };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
        window.Show();
        Settle(window);

        var items = window.GetVisualDescendants().OfType<ItemsControl>().Single();
        foreach (var row in vm.Rows)
        {
            var built = (Control)items.ItemTemplate!.Build(row)!;
            built.DataContext = row;
            stack.Children.Add(built);
        }

        Settle(window);
        return window;
    }

    private static void Settle(Window window)
    {
        for (int i = 0; i < 3; i++)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static T[] Visible<T>(Window window) where T : Visual =>
        window.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible).ToArray();

    private string? Stored(string key)
    {
        using var context = NewContext();
        return context.PluginSettingStates.Where(s => s.PluginKey == Key && s.Key == key).Select(s => s.Value).FirstOrDefault();
    }

    [Fact]
    public void The_view_loads_and_shows_the_title_and_one_row_per_setting()
    {
        var window = Show(Access());
        try
        {
            var texts = Visible<TextBlock>(window).Select(t => t.Text).ToList();

            Assert.Contains("View Plugin settings", texts);
            foreach (string label in new[] { "API URL", "Mode", "Limit", "Enabled", "API token" })
            {
                Assert.Contains(label, texts);
            }

            Assert.Contains("Where to sync", texts);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void The_header_offers_import_export_and_reset_all_and_a_stored_value_offers_a_row_reset()
    {
        var access = Access();
        var window = Show(access);
        try
        {
            var buttons = Visible<Button>(window).Select(b => b.Content as string).ToList();
            Assert.Contains("Import…", buttons);
            Assert.Contains("Export…", buttons);
            Assert.Contains("Reset all", buttons);
            Assert.DoesNotContain("Reset to default", buttons);
        }
        finally
        {
            window.Close();
        }

        access.Set(Key, "limit", "42");
        window = Show(access);
        try
        {
            Assert.Single(Visible<Button>(window), b => b.Content as string == "Reset to default");
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void A_locked_setting_with_a_value_shows_a_disabled_input_and_an_unlock_button()
    {
        var access = Access("""<Setting key="url" label="API URL" type="text" default="https://default.example" locked="true"/>""");
        access.Set(Key, "url", "https://mine.example");
        var window = Show(access);
        try
        {
            var box = Assert.Single(Visible<TextBox>(window), t => t.Text == "https://mine.example");
            Assert.False(box.IsEnabled);
            Assert.Single(Visible<Button>(window), b => b.Content as string == "Unlock");
            Assert.DoesNotContain(Visible<Button>(window), b => b.Content as string == "Reset to default");
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Each_setting_type_shows_exactly_its_own_control()
    {
        var window = Show(Access());
        try
        {
            Assert.Single(Visible<ToggleSwitch>(window));
            Assert.Single(Visible<SuggestBox>(window));

            var textBoxes = Visible<TextBox>(window).Where(t => t.FindAncestorOfType<SuggestBox>() is null).ToArray();
            Assert.Equal(3, textBoxes.Length);
            Assert.Single(textBoxes, t => t.PasswordChar == '●');
            Assert.Equal(2, textBoxes.Count(t => t.PasswordChar == default));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void The_values_arrive_in_the_controls()
    {
        var access = Access();
        access.Set(Key, "limit", "42");
        var window = Show(access);
        try
        {
            var texts = Visible<TextBox>(window).Select(t => t.Text).ToList();

            Assert.Contains("https://default.example", texts);
            Assert.Contains("42", texts);
            Assert.True(Visible<ToggleSwitch>(window).Single().IsChecked);
            Assert.Equal("Fast", Visible<SuggestBox>(window).Single().Text);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Typing_into_the_real_text_box_saves_the_setting()
    {
        var access = Access();
        var window = Show(access);
        try
        {
            var url = Visible<TextBox>(window).Single(t => t.Text == "https://default.example");

            url.Text = "https://typed.example";
            Settle(window);

            Assert.Equal("https://typed.example", Stored("url"));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Flipping_the_real_toggle_saves_the_setting()
    {
        var access = Access();
        var window = Show(access);
        try
        {
            Visible<ToggleSwitch>(window).Single().IsChecked = false;
            Settle(window);

            Assert.Equal("false", Stored("enabled"));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void Typing_a_secret_into_the_masked_box_stores_it_encrypted()
    {
        var access = Access();
        var window = Show(access);
        try
        {
            var secretBox = Visible<TextBox>(window).Single(t => t.PasswordChar == '●');

            secretBox.Text = "hunter2";
            Settle(window);

            Assert.Equal("fake:hunter2", Stored("token"));
            Assert.Equal("hunter2", access.Get(Key, "token"));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void An_invalid_edit_shows_its_message_in_the_view_and_is_not_saved()
    {
        var access = Access();
        access.Set(Key, "limit", "20");
        var window = Show(access);
        try
        {
            var limit = Visible<TextBox>(window).Single(t => t.Text == "20" && t.PasswordChar == default);

            limit.Text = "5000";
            Settle(window);

            Assert.Contains(Visible<TextBlock>(window), t => t.Text?.Contains("at most 100") == true);
            Assert.Equal("20", Stored("limit"));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void An_invalid_stored_value_shows_its_flag_as_soon_as_the_overlay_opens()
    {
        var access = Access();
        using (var context = NewContext())
        {
            context.PluginSettingStates.Add(new Paperbunkr.Data.Entities.PluginSettingState { PluginKey = Key, Key = "limit", Value = "5000" });
            context.SaveChanges();
        }

        var window = Show(access);
        try
        {
            Assert.Contains(Visible<TextBlock>(window), t => t.Text?.Contains("'5000' isn't valid") == true);
            Assert.Equal("5000", Stored("limit"));
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void A_setting_with_no_problem_shows_no_error_text()
    {
        var window = Show(Access());
        try
        {
            Assert.DoesNotContain(Visible<TextBlock>(window), t => t.Text?.Contains("isn't valid") == true || t.Text?.Contains("Must be") == true);
        }
        finally
        {
            window.Close();
        }
    }
}
