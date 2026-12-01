using MinimalNative;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Hooks;
using Paperbunkr.Plugins.Native;
using ThrowingNative;

namespace Paperbunkr.Plugins.Tests;

public sealed class NativePluginTests
{
    private static string MinimalNativeAssemblyPath => typeof(MinimalNativePlugin).Assembly.Location;
    private static string ThrowingNativeAssemblyPath => typeof(ThrowingNativePlugin).Assembly.Location;

    private static string WriteNativeManifest(string? scriptPluginDir = null, string key = "minimal-native", string? assemblyPath = null, string? intoDir = null)
    {
        string dir = intoDir ?? Directory.CreateTempSubdirectory("clm-native-test-").FullName;
        Directory.CreateDirectory(dir);
        string xml =
            $"""
             <Plugin key="{key}" name="Minimal Native" tier="Native" assembly="{assemblyPath ?? MinimalNativeAssemblyPath}">
             </Plugin>
             """;
        File.WriteAllText(Path.Combine(dir, "plugin.xml"), xml);

        if (scriptPluginDir is not null)
        {
            string scriptDir = Path.Combine(dir, "script-sibling");
            Directory.CreateDirectory(scriptDir);
            foreach (string file in Directory.GetFiles(scriptPluginDir))
            {
                File.Copy(file, Path.Combine(scriptDir, Path.GetFileName(file)));
            }
        }

        return dir;
    }

    [Fact]
    public void Native_plugin_loads_and_registers_its_commands()
    {
        string pluginsRoot = WriteNativeManifest();
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        Assert.Equal(3, engine.AllCommands.Count);
        Assert.All(engine.AllCommands, c => Assert.False(c.IsBroken));
        Assert.Contains(engine.AllCommands, c => c.Key == "minimal-native.startup" && c.Hook == PluginHooks.Startup);
        Assert.Contains(engine.AllCommands, c => c.Key == "minimal-native.count-books" && c.Hook == PluginHooks.Library);
    }

    [Fact]
    public async Task Native_startup_command_invokes_through_the_normal_engine_path()
    {
        string pluginsRoot = WriteNativeManifest();
        var engine = new PluginEngine();
        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        var results = await engine.InvokeAsync(PluginHooks.Startup, env => new StartupHookGlobals { Environment = env });

        var result = Assert.Single(results.Where(r => r.Command.Key == "minimal-native.startup"));
        Assert.True(result.Success);
        Assert.Equal("native-startup-ran", result.ReturnValue);
    }

    [Fact]
    public async Task Native_library_command_receives_the_right_clicked_books()
    {
        string pluginsRoot = WriteNativeManifest();
        var engine = new PluginEngine();
        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        var books = new List<Issue> { new() { Id = 1, SeriesId = 1 }, new() { Id = 2, SeriesId = 1 } };
        var results = await engine.InvokeAsync(PluginHooks.Library, env => new BooksHookGlobals { Environment = env, Books = books });

        var result = Assert.Single(results);
        Assert.True(result.Success);
        Assert.Equal(2, result.ReturnValue);
    }

    [Fact]
    public async Task Initialize_runs_once_per_plugin_before_any_command_is_invokable()
    {
        string pluginsRoot = WriteNativeManifest();
        var engine = new PluginEngine();
        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        var results = await engine.InvokeAsync(PluginHooks.Startup, env => new StartupHookGlobals { Environment = env });

        var result = Assert.Single(results.Where(r => r.Command.Key == "minimal-native.was-initialized"));
        Assert.True(result.Success);
        Assert.Equal(true, result.ReturnValue);
    }

    [Fact]
    public void A_manifest_environment_that_is_not_native_capable_contributes_no_commands()
    {
        string pluginsRoot = WriteNativeManifest();
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakePluginEnvironment());

        Assert.Empty(engine.AllCommands);
    }

    [Fact]
    public void Native_and_scripted_commands_coexist_in_the_same_discovery_pass()
    {
        string franchiseToolsDir = Path.Combine(AppContext.BaseDirectory, "SamplePlugins", "FranchiseTools");
        string pluginsRoot = WriteNativeManifest(franchiseToolsDir);
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        Assert.Equal(6, engine.AllCommands.Count);
        Assert.Contains(engine.AllCommands, c => c.Key == "minimal-native.startup");
        Assert.Contains(engine.AllCommands, c => c.Key == "franchise-tools.startup");
    }

    [Fact]
    public void A_successful_native_load_records_a_null_LoadError_with_the_real_module_instance()
    {
        string pluginsRoot = WriteNativeManifest();
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        NativePluginLoadResult result = engine.NativeLoadResults["minimal-native"];
        Assert.Null(result.LoadError);
        Assert.NotNull(result.Module);
    }

    [Fact]
    public void A_native_plugin_whose_constructor_throws_records_a_LoadError_and_contributes_no_commands()
    {
        string pluginsRoot = WriteNativeManifest(key: "throwing-native", assemblyPath: ThrowingNativeAssemblyPath);
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        Assert.DoesNotContain(engine.AllCommands, c => c.PluginKey == "throwing-native");
        NativePluginLoadResult result = engine.NativeLoadResults["throwing-native"];
        Assert.Null(result.Module);
        Assert.Contains("Simulated native plugin load failure", result.LoadError);
    }

    [Fact]
    public void Two_packages_sharing_the_same_manifest_key_produce_a_single_duplicate_key_LoadError()
    {
        string pluginsRoot = Directory.CreateTempSubdirectory("clm-dup-native-test-").FullName;
        WriteNativeManifest(key: "minimal-native", intoDir: Path.Combine(pluginsRoot, "aaa-first"));
        WriteNativeManifest(key: "minimal-native", intoDir: Path.Combine(pluginsRoot, "zzz-second"));
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        NativePluginLoadResult result = engine.NativeLoadResults["minimal-native"];
        Assert.Contains("Duplicate plugin key", result.LoadError);
    }

    [Fact]
    public void An_installed_Cluster_Library_Manager_is_not_loaded_and_says_it_is_now_built_in()
    {
        string pluginsRoot = Directory.CreateTempSubdirectory("clm-retired-native-test-").FullName;
        WriteNativeManifest(key: "cluster-library-manager", intoDir: Path.Combine(pluginsRoot, "clm"));
        var engine = new PluginEngine();

        engine.Discover(pluginsRoot, new FakeNativePluginEnvironment());

        NativePluginLoadResult result = engine.NativeLoadResults["cluster-library-manager"];
        Assert.Null(result.Module);
        Assert.Contains("Now built in", result.LoadError);
        Assert.Empty(engine.AllCommands.Where(c => c.PluginKey == "cluster-library-manager"));
    }

    [Fact]
    public void A_different_native_plugin_is_unaffected_by_the_retirement_list()
    {
        Assert.DoesNotContain("minimal-native", PluginEngine.RetiredPluginKeys.Keys);
        Assert.Contains("cluster-library-manager", PluginEngine.RetiredPluginKeys.Keys);
    }
}
