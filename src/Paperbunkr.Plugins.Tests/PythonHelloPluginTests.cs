using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins.Tests;

public sealed class PythonHelloPluginTests
{
    private static string PluginsRoot => Path.Combine(AppContext.BaseDirectory, "SamplePlugins", "PythonHello");

    [Fact]
    public async Task Startup_hook_runs_through_the_real_engine_and_returns_its_message()
    {
        var environment = new FakePluginEnvironment();
        var engine = new PluginEngine();
        engine.Discover(PluginsRoot, environment);

        Command cmd = Assert.Single(engine.AllCommands);
        Assert.IsType<PythonCommand>(cmd);
        Assert.False(cmd.IsBroken);

        var results = await engine.InvokeAsync(PluginHooks.Startup, env => new StartupHookGlobals { Environment = env });

        var result = Assert.Single(results);
        Assert.True(result.Success, result.Error?.ToString());
        Assert.Contains("active", (string)result.ReturnValue!);

        var job = Assert.Single(environment.RecordedActivity.Jobs);
        Assert.Equal("Saying hello", job.Title);
        Assert.Equal(new[] { "Starting up" }, job.Reports);
        Assert.Equal("Succeeded: Python Hello is ready", job.Outcome);
    }
}
