using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Automation;
using Paperbunkr.Plugins.Hooks;
using Paperbunkr.Plugins.Theme;

namespace Paperbunkr.Plugins;

public sealed class CSharpCommand : Command
{
    private static readonly ScriptOptions Options = ScriptOptions.Default
        .WithReferences(
            typeof(object).Assembly,
            typeof(Enumerable).Assembly,
            typeof(Issue).Assembly,
            typeof(IPluginEnvironment).Assembly)
        .WithMetadataResolver(BlockedMetadataReferenceResolver.Instance)
        .WithImports(
            "System",
            "System.Linq",
            "System.Collections.Generic",
            "System.Threading.Tasks",
            "Paperbunkr.Data.Entities",
            "Paperbunkr.Data.Events",
            "Paperbunkr.Plugins",
            "Paperbunkr.Plugins.Abstractions.Native",
            "Paperbunkr.Plugins.Automation",
            "Paperbunkr.Plugins.Theme",
            "Paperbunkr.Plugins.Hooks");

    public required string ScriptPath { get; init; }

    private Script<object>? _script;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Path, DateTime Stamp, string Hook), (Script<object>? Script, string? Error)> s_compiled = new();

    public override void PreCompile()
    {
        try
        {
            var (script, error) = CompileCached(ScriptPath, Hook);
            _script = script;
            if (error is not null)
            {
                CompileError = error;
            }
        }
        catch (Exception ex)
        {
            CompileError = ex.Message;
            _script = null;
        }
    }

    public static void Warm(string scriptPath, string hook)
    {
        try
        {
            CompileCached(scriptPath, hook);
        }
        catch (Exception)
        {
        }
    }

    private static (Script<object>? Script, string? Error) CompileCached(string scriptPath, string hook) =>
        s_compiled.GetOrAdd((scriptPath, File.GetLastWriteTimeUtc(scriptPath), hook), static key =>
        {
            string code = File.ReadAllText(key.Path);
            Type globalsType = PluginGlobalsTypeMap.Resolve(key.Hook);
            var script = CSharpScript.Create<object>(code, Options, globalsType);
            var errors = script.Compile().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            return errors.Count > 0
                ? ((Script<object>?)null, string.Join('\n', errors.Select(e => e.ToString())))
                : (script, (string?)null);
        });

    protected override async Task<object?> OnInvokeAsync(PluginGlobals globals)
    {
        if (_script is null)
        {
            throw new InvalidOperationException($"Command '{Key}' has no compiled script (CompileError: {CompileError}).");
        }

        ScriptState<object> state = await _script.RunAsync(globals).ConfigureAwait(false);
        return state.ReturnValue;
    }
}

internal sealed class BlockedMetadataReferenceResolver : MetadataReferenceResolver
{
    public static readonly BlockedMetadataReferenceResolver Instance = new();

    private readonly MetadataReferenceResolver _inner = ScriptMetadataResolver.Default;

    public override bool ResolveMissingAssemblies => true;

    public override PortableExecutableReference? ResolveMissingAssembly(MetadataReference definition, AssemblyIdentity referenceIdentity) =>
        PluginSandboxDenylist.IsDenied(referenceIdentity.Name) ? null : _inner.ResolveMissingAssembly(definition, referenceIdentity);

    public override ImmutableArray<PortableExecutableReference> ResolveReference(string reference, string? baseFilePath, MetadataReferenceProperties properties)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(reference.Trim());
        System.Reflection.Assembly? already = name switch
        {
            "Paperbunkr.Plugins.Abstractions" => typeof(IPluginEnvironment).Assembly,
            "Paperbunkr.Data" => typeof(Paperbunkr.Data.Entities.Issue).Assembly,
            _ => null,
        };

        return already is null || string.IsNullOrEmpty(already.Location)
            ? ImmutableArray<PortableExecutableReference>.Empty
            : ImmutableArray.Create(MetadataReference.CreateFromFile(already.Location, properties));
    }

    public override bool Equals(object? other) => other is BlockedMetadataReferenceResolver;

    public override int GetHashCode() => typeof(BlockedMetadataReferenceResolver).GetHashCode();
}
