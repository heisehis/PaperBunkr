using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins.Tests;

public sealed class DuplicateFinderPluginTests
{
    private static string PluginsRoot => Path.Combine(AppContext.BaseDirectory, "SamplePlugins", "DuplicateFinder");

    private static PluginEngine DiscoverEngine(FakePluginEnvironment.FakeApplication? app = null)
    {
        var engine = new PluginEngine();
        engine.Discover(PluginsRoot, new FakePluginEnvironment(app));
        return engine;
    }

    [Fact]
    public void All_three_commands_compile_cleanly()
    {
        var engine = DiscoverEngine();

        Assert.Equal(3, engine.AllCommands.Count);
        Assert.All(engine.AllCommands, c => Assert.False(c.IsBroken));
    }

    [Fact]
    public async Task Startup_hook_runs_and_returns_its_activation_message()
    {
        var engine = DiscoverEngine();

        var results = await engine.InvokeAsync(PluginHooks.Startup, env => new StartupHookGlobals { Environment = env });

        var result = Assert.Single(results);
        Assert.True(result.Success);
        Assert.Contains("active", (string)result.ReturnValue!);
    }

    [Fact]
    public async Task Library_hook_flags_a_selected_issue_that_has_a_duplicate_elsewhere_in_the_library()
    {
        var app = new FakePluginEnvironment.FakeApplication
        {
            Library = new List<Issue>
            {
                new() { Id = 1, SeriesId = 10, Number = "1" },
                new() { Id = 2, SeriesId = 10, Number = "1" },
                new() { Id = 3, SeriesId = 10, Number = "2" },
            },
        };
        var engine = DiscoverEngine(app);

        var rightClicked = new List<Issue> { app.Library[0] };
        var results = await engine.InvokeAsync(PluginHooks.Library, env => new BooksHookGlobals { Environment = env, Books = rightClicked });

        var result = Assert.Single(results);
        Assert.True(result.Success);
        var duplicates = Assert.IsAssignableFrom<List<string>>(result.ReturnValue);
        Assert.Single(duplicates);
        Assert.Single(app.AskedQuestions);
    }

    [Fact]
    public async Task Library_hook_checks_every_book_in_a_multi_issue_selection()
    {
        var app = new FakePluginEnvironment.FakeApplication
        {
            Library = new List<Issue>
            {
                new() { Id = 1, SeriesId = 10, Number = "1" },
                new() { Id = 2, SeriesId = 10, Number = "1" },
                new() { Id = 3, SeriesId = 20, Number = "5" },
                new() { Id = 4, SeriesId = 20, Number = "5" },
                new() { Id = 5, SeriesId = 30, Number = "9" },
            },
        };
        var engine = DiscoverEngine(app);

        var selection = new List<Issue> { app.Library[0], app.Library[2] };
        var results = await engine.InvokeAsync(PluginHooks.Library, env => new BooksHookGlobals { Environment = env, Books = selection });

        var result = Assert.Single(results);
        Assert.True(result.Success);
        var duplicates = Assert.IsAssignableFrom<List<string>>(result.ReturnValue);
        Assert.Equal(2, duplicates.Count);
    }

    [Fact]
    public async Task Library_hook_asks_no_question_when_the_selected_issue_has_no_duplicate()
    {
        var app = new FakePluginEnvironment.FakeApplication
        {
            Library = new List<Issue>
            {
                new() { Id = 1, SeriesId = 10, Number = "1" },
                new() { Id = 2, SeriesId = 10, Number = "2" },
            },
        };
        var engine = DiscoverEngine(app);

        var rightClicked = new List<Issue> { app.Library[0] };
        var results = await engine.InvokeAsync(PluginHooks.Library, env => new BooksHookGlobals { Environment = env, Books = rightClicked });

        Assert.True(results.Single().Success);
        Assert.Empty(app.AskedQuestions);
    }

    [Fact]
    public async Task CreateBookList_hook_returns_one_group_per_series_and_number_that_repeats()
    {
        var app = new FakePluginEnvironment.FakeApplication
        {
            Library = new List<Issue>
            {
                new() { Id = 1, SeriesId = 10, Number = "1" },
                new() { Id = 2, SeriesId = 10, Number = "1" },
                new() { Id = 3, SeriesId = 20, Number = "5" },
            },
        };
        var engine = DiscoverEngine(app);

        var results = await engine.InvokeAsync(PluginHooks.CreateBookList, env => new CreateBookListHookGlobals { Environment = env });

        var result = Assert.Single(results);
        Assert.True(result.Success);
        var groups = Assert.IsAssignableFrom<List<PluginBookGroup>>(result.ReturnValue);
        var group = Assert.Single(groups);
        Assert.Equal(new[] { 1, 2 }, group.Books.Select(i => i.Id).OrderBy(id => id));
    }

    [Fact]
    public async Task CreateBookList_hook_suggests_keeping_the_copy_with_a_real_file_over_a_placeholder()
    {
        var app = new FakePluginEnvironment.FakeApplication
        {
            Library = new List<Issue>
            {
                new() { Id = 1, SeriesId = 10, Number = "1", IsPlaceholder = true },
                new() { Id = 2, SeriesId = 10, Number = "1", FilePath = @"C:\comics\real.cbz", IsPlaceholder = false },
            },
        };
        var engine = DiscoverEngine(app);

        var results = await engine.InvokeAsync(PluginHooks.CreateBookList, env => new CreateBookListHookGlobals { Environment = env });

        var result = Assert.Single(results);
        Assert.True(result.Success);
        var group = Assert.Single(Assert.IsAssignableFrom<List<PluginBookGroup>>(result.ReturnValue));
        Assert.Equal(2, group.SuggestedKeepIssueId);
    }
}
