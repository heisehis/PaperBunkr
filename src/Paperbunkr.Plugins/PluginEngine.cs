using Paperbunkr.Plugins.Abstractions.Native;
using Paperbunkr.Plugins.Hooks;
using Paperbunkr.Plugins.Native;

namespace Paperbunkr.Plugins;

public sealed record PluginInvocationResult(Command Command, bool Success, object? ReturnValue, Exception? Error);

public sealed record NativePluginLoadResult(INativePluginModule? Module, string? LoadError);

public sealed record PluginApiInfo(string? RequiresApi, Version? Declared, string? BlockedReason);

public sealed class PluginApiMismatchException : Exception
{
    public PluginApiMismatchException(string message, Exception inner) : base(message, inner)
    {
    }
}

public sealed class PluginEngine
{
    private readonly CommandCollection _commands = new();
    private readonly Dictionary<string, NativePluginLoadResult> _nativeLoadResults = new();

    public IReadOnlyList<Command> AllCommands => _commands;

    public IReadOnlyDictionary<string, NativePluginLoadResult> NativeLoadResults => _nativeLoadResults;

    private readonly Dictionary<string, PluginApiInfo> _packageApi = new();

    public IReadOnlyDictionary<string, PluginApiInfo> PackageApiInfo => _packageApi;

    private readonly Dictionary<string, string> _packageNames = new();
    private readonly Dictionary<string, string> _packageFolders = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> PackageFolders => _packageFolders;

    private readonly Dictionary<string, PluginFieldSchema> _fieldSchemas = new();
    private readonly Dictionary<string, IReadOnlyList<string>> _networkHosts = new();

    public IReadOnlyDictionary<string, PluginFieldSchema> FieldSchemas => _fieldSchemas;

    public IReadOnlyDictionary<string, IReadOnlyList<string>> NetworkHosts => _networkHosts;
    private readonly Dictionary<string, PluginSettingsSchema> _settingsSchemas = new();

    public IReadOnlyDictionary<string, PluginSettingsSchema> SettingsSchemas => _settingsSchemas;

    public void RejectPackage(string pluginKey, string reason)
    {
        _commands.RemoveAll(c => c.PluginKey == pluginKey);
        _settingsSchemas.Remove(pluginKey);
        _fieldSchemas.Remove(pluginKey);
        if (_nativeLoadResults.TryGetValue(pluginKey, out NativePluginLoadResult? existing))
        {
            (existing.Module as IDisposable)?.Dispose();
            _nativeLoadResults[pluginKey] = new NativePluginLoadResult(null, reason);
        }

        if (_packageApi.TryGetValue(pluginKey, out PluginApiInfo? info))
        {
            _packageApi[pluginKey] = info with { BlockedReason = reason };
        }
    }

    public IReadOnlyDictionary<string, string> PackageNames => _packageNames;

    public static IReadOnlyDictionary<string, string> RetiredPluginKeys { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["cluster-library-manager"] = "Now built in: ComicVine scraping and library organizing are part of Paperbunkr itself " +
            "(right-click comics → Scrape / Organize; settings under Preferences → Organize & Scrape). This plugin is no longer needed and is not loaded; you can remove it.",
    };

    public static void WarmScripts(string pluginsRoot)
    {
        try
        {
            if (!Directory.Exists(pluginsRoot))
            {
                return;
            }

            foreach (string manifestFile in Directory.EnumerateFiles(pluginsRoot, "plugin.xml", SearchOption.AllDirectories))
            {
                try
                {
                    PluginManifest? manifest = XmlPluginInitializer.ReadManifest(manifestFile);
                    if (manifest is not null && string.Equals(manifest.Tier, "Native", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (PluginApiCompatibility.Evaluate(manifest?.RequiresApi, PluginApi.Current).Reason is not null)
                    {
                        continue;
                    }

                    if (manifest is not null)
                    {
                        PluginSettingsSchema? schema = PluginSettingsSchema.Parse(manifest, out string? schemaError);
                        if (schemaError is not null
                            || (schema is not null && manifest.Commands.Any(c => string.Equals(c.Hook, PluginHooks.ConfigScript, StringComparison.OrdinalIgnoreCase))))
                        {
                            continue;
                        }
                    }

                    foreach (Command cmd in XmlPluginInitializer.GetCommands(manifestFile))
                    {
                        if (cmd is CSharpCommand script)
                        {
                            CSharpCommand.Warm(script.ScriptPath, script.Hook);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
        }
        catch (Exception)
        {
        }
    }

    public void Discover(string pluginsRoot, IPluginEnvironment baseEnvironment)
    {
        foreach (NativePluginLoadResult previous in _nativeLoadResults.Values)
        {
            try
            {
                (previous.Module as IDisposable)?.Dispose();
            }
            catch (Exception)
            {
            }
        }

        _commands.Clear();
        _nativeLoadResults.Clear();
        _packageApi.Clear();
        _packageNames.Clear();
        _packageFolders.Clear();
        _settingsSchemas.Clear();
        _fieldSchemas.Clear();
        _networkHosts.Clear();
        if (!Directory.Exists(pluginsRoot))
        {
            return;
        }

        var configCommands = new List<Command>();
        foreach (string manifestFile in Directory.EnumerateFiles(pluginsRoot, "plugin.xml", SearchOption.AllDirectories))
        {
            string pluginDir = Path.GetDirectoryName(manifestFile) ?? pluginsRoot;

            PluginManifest? manifest = XmlPluginInitializer.ReadManifest(manifestFile);

            PluginApiCompatibility compat = PluginApiCompatibility.Evaluate(manifest?.RequiresApi, PluginApi.Current);

            string? blockedReason = compat.Reason;
            PluginSettingsSchema? schema = null;
            if (manifest is not null && blockedReason is null)
            {
                schema = PluginSettingsSchema.Parse(manifest, out string? schemaError);
                if (schemaError is null && schema is not null
                    && manifest.Commands.Any(c => string.Equals(c.Hook, PluginHooks.ConfigScript, StringComparison.OrdinalIgnoreCase)))
                {
                    schemaError = "the plugin declares both <Settings> and a ConfigScript command - a plugin can have only one settings definition";
                }

                if (schemaError is not null)
                {
                    blockedReason = $"invalid <Settings>: {schemaError}";
                    schema = null;
                }
            }

            PluginFieldSchema? fieldSchema = null;
            IReadOnlyList<string>? networkHosts = null;
            if (manifest is not null && blockedReason is null)
            {
                string declaredKey = string.IsNullOrWhiteSpace(manifest.Key) ? Path.GetFileName(pluginDir) : manifest.Key;
                fieldSchema = PluginFieldSchema.Parse(declaredKey, manifest, out string? fieldError);
                if (fieldError is not null)
                {
                    blockedReason = $"invalid <Fields>: {fieldError}";
                    fieldSchema = null;
                }

                networkHosts = PluginNetworkHosts.Parse(manifest, out string? networkError);
                if (networkError is not null)
                {
                    blockedReason ??= $"invalid <Network>: {networkError}";
                    networkHosts = null;
                }
            }

            if (manifest is not null)
            {
                string apiKey = string.IsNullOrWhiteSpace(manifest.Key) ? Path.GetFileName(pluginDir) : manifest.Key;
                _packageApi[apiKey] = new PluginApiInfo(manifest.RequiresApi, compat.Declared, blockedReason);
                _packageNames[apiKey] = string.IsNullOrWhiteSpace(manifest.Name) ? apiKey : manifest.Name;
                _packageFolders[apiKey] = pluginDir;
                if (schema is not null)
                {
                    _settingsSchemas[apiKey] = schema;
                }

                if (fieldSchema is not null)
                {
                    _fieldSchemas[apiKey] = fieldSchema;
                }

                _networkHosts[apiKey] = networkHosts ?? Array.Empty<string>();
            }

            if (manifest is not null && string.Equals(manifest.Tier, "Native", StringComparison.OrdinalIgnoreCase))
            {
                DiscoverNative(manifest, pluginDir, baseEnvironment, compat, blockedReason);
                continue;
            }

            if (blockedReason is not null)
            {
                continue;
            }

            foreach (Command cmd in XmlPluginInitializer.GetCommands(manifestFile))
            {
                cmd.DeclaredApi = compat.Declared;
                if (!cmd.Initialize(baseEnvironment, pluginDir))
                {
                    continue;
                }

                cmd.PreCompile();

                if (cmd.IsBroken)
                {
                    cmd.AppendVersionHint(PluginApiCompatibility.FailureHint(cmd.DeclaredApi, PluginApi.Current, driftShapedFailure: false));
                }

                if (cmd.Hook == PluginHooks.ConfigScript)
                {
                    configCommands.Add(cmd);
                    continue;
                }

                if (_commands.Any(c => c.Key == cmd.Key))
                {
                    continue;
                }

                _commands.Add(cmd);
            }
        }

        foreach (Command cfg in configCommands)
        {
            Command? owner = _commands.FirstOrDefault(c => c.Key == cfg.Key);
            if (owner is not null)
            {
                owner.Configure = cfg;
            }
        }
    }

    private void DiscoverNative(PluginManifest manifest, string pluginDir, IPluginEnvironment baseEnvironment, PluginApiCompatibility compat, string? blockedReason)
    {
        if (baseEnvironment is not INativePluginEnvironment nativeEnvironment)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(manifest.Assembly))
        {
            return;
        }

        string assemblyPath = Path.Combine(pluginDir, manifest.Assembly);
        if (!File.Exists(assemblyPath))
        {
            return;
        }

        if (File.Exists(Path.Combine(pluginDir, ".remove")))
        {
            return;
        }

        string pluginKey = string.IsNullOrWhiteSpace(manifest.Key) ? Path.GetFileName(pluginDir) : manifest.Key;

        if (RetiredPluginKeys.TryGetValue(pluginKey, out string? retiredMessage))
        {
            _nativeLoadResults[pluginKey] = new NativePluginLoadResult(null, retiredMessage);
            return;
        }

        if (_nativeLoadResults.ContainsKey(pluginKey))
        {
            _nativeLoadResults[pluginKey] = new NativePluginLoadResult(null,
                $"Duplicate plugin key '{pluginKey}' - more than one installed plugin folder declares this key.");
            return;
        }

        if (blockedReason is not null)
        {
            _nativeLoadResults[pluginKey] = new NativePluginLoadResult(null, blockedReason);
            return;
        }

        try
        {
            (INativePluginModule module, IReadOnlyList<NativeCommand> commands) = PluginLoadContext.LoadPlugin(assemblyPath, pluginKey, nativeEnvironment);
            _nativeLoadResults[pluginKey] = new NativePluginLoadResult(module, null);

            foreach (NativeCommand cmd in commands)
            {
                cmd.DeclaredApi = compat.Declared;
                if (!cmd.Initialize(baseEnvironment, pluginDir))
                {
                    continue;
                }

                if (_commands.Any(c => c.Key == cmd.Key))
                {
                    continue;
                }

                _commands.Add(cmd);
            }
        }
        catch (Exception ex)
        {
            Exception real = ex is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : ex;
            string? hint = PluginApiCompatibility.FailureHint(compat.Declared, PluginApi.Current, IsDriftShaped(real));
            _nativeLoadResults[pluginKey] = new NativePluginLoadResult(null, hint is null ? real.Message : $"{real.Message} ({hint})");
        }
    }

    public IEnumerable<Command> GetCommands(string hook) => _commands.Where(c => c.Enabled && !c.IsBroken && c.IsHook(hook));

    public async Task<IReadOnlyList<PluginInvocationResult>> InvokeAsync<TGlobals>(string hook, Func<IPluginEnvironment, TGlobals> globalsFactory)
        where TGlobals : PluginGlobals
    {
        var results = new List<PluginInvocationResult>();
        foreach (Command cmd in GetCommands(hook))
        {
            if (cmd.Environment is null)
            {
                continue;
            }

            TGlobals globals = globalsFactory(cmd.Environment);
            try
            {
                object? returnValue = await cmd.InvokeAsync(globals).ConfigureAwait(false);
                results.Add(new PluginInvocationResult(cmd, true, returnValue, null));
            }
            catch (Exception ex)
            {
                results.Add(new PluginInvocationResult(cmd, false, null, WithVersionHint(cmd, ex)));
            }
        }

        return results;
    }

    private static bool IsDriftShaped(Exception ex) =>
        ex is MissingMemberException or TypeLoadException or System.Reflection.ReflectionTypeLoadException
            or FileLoadException or BadImageFormatException;

    private static Exception WithVersionHint(Command cmd, Exception ex)
    {
        Exception real = ex;
        while (real.InnerException is not null && real is System.Reflection.TargetInvocationException or AggregateException)
        {
            real = real.InnerException;
        }

        if (!IsDriftShaped(real))
        {
            return ex;
        }

        string? hint = PluginApiCompatibility.FailureHint(cmd.DeclaredApi, PluginApi.Current, driftShapedFailure: true);
        return hint is null ? ex : new PluginApiMismatchException($"{real.Message} ({hint})", ex);
    }
}
