using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins;

public abstract class Command
{
    public required string PluginKey { get; init; }

    public required string Hook { get; init; }

    public required string Key { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public string? Shortcut { get; init; }

    public string? Image { get; init; }

    public bool ConfirmWrites { get; init; }

    public string? Menus { get; init; }

    public bool Toolbar { get; init; }

    public static class MenuNames
    {
        public const string Library = "library";
        public const string Detail = "detail";
        public const string ReadingList = "readinglist";
        public const string Books = "books";
    }

    public bool ShowsInMenu(string menu)
    {
        if (string.IsNullOrWhiteSpace(Menus))
        {
            return Hook switch
            {
                PluginHooks.Library => menu is MenuNames.Library or MenuNames.Detail,
                PluginHooks.Books => menu == MenuNames.Books,
                _ => false,
            };
        }

        return Menus.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(m => string.Equals(m, menu, StringComparison.OrdinalIgnoreCase));
    }

    public bool Enabled { get; set; } = true;

    public IPluginEnvironment? Environment { get; private set; }

    public Command? Configure { get; set; }

    public string? CompileError { get; protected set; }

    public bool IsBroken => CompileError is not null;

    public Version? DeclaredApi { get; set; }

    internal void AppendVersionHint(string? hint)
    {
        if (CompileError is not null && hint is not null)
        {
            CompileError = $"{CompileError} ({hint})";
        }
    }

    public bool IsHook(params string[] hooks) => hooks.Contains(Hook);

    public bool Initialize(IPluginEnvironment env, string pluginPath)
    {
        try
        {
            Environment = (IPluginEnvironment)env.Clone();
            Environment.CommandPath = pluginPath;
            Environment.PluginKey = PluginKey;
            OnInitialize(pluginPath);
            return true;
        }
        catch (Exception ex)
        {
            CompileError = ex.Message;
            return false;
        }
    }

    public CommandStats Stats { get; } = new();

    public async Task<object?> InvokeAsync(PluginGlobals globals)
    {
        using var _ = PluginInvocationContext.Enter(PluginKey, ConfirmWrites);

        var timer = System.Diagnostics.Stopwatch.StartNew();
        bool failed = false;
        try
        {
            return await OnInvokeAsync(globals).ConfigureAwait(false);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            timer.Stop();
            Stats.RecordRun(timer.Elapsed, failed);
        }
    }

    protected virtual void OnInitialize(string pluginPath)
    {
    }

    public virtual void PreCompile()
    {
    }

    protected abstract Task<object?> OnInvokeAsync(PluginGlobals globals);
}
