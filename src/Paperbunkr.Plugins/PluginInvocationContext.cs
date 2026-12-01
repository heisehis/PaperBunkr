namespace Paperbunkr.Plugins;

public sealed class PluginInvocationContext
{
    private static readonly AsyncLocal<PluginInvocationContext?> CurrentContext = new();

    private PluginInvocationContext(string pluginKey, bool requiresWriteConfirmation)
    {
        PluginKey = pluginKey;
        RequiresWriteConfirmation = requiresWriteConfirmation;
    }

    public static PluginInvocationContext? Current => CurrentContext.Value;

    public string PluginKey { get; }

    public bool RequiresWriteConfirmation { get; }

    public bool WritesConfirmed { get; set; }

    public bool WritesAllowed => !RequiresWriteConfirmation || WritesConfirmed;

    public static Scope Enter(string pluginKey, bool requiresWriteConfirmation)
    {
        var previous = CurrentContext.Value;
        CurrentContext.Value = new PluginInvocationContext(pluginKey, requiresWriteConfirmation);
        return new Scope(previous);
    }

    public readonly struct Scope : IDisposable
    {
        private readonly PluginInvocationContext? _previous;

        internal Scope(PluginInvocationContext? previous) => _previous = previous;

        public void Dispose() => CurrentContext.Value = _previous;
    }
}
