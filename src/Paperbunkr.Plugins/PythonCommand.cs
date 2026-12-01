using System.Text.RegularExpressions;
using IronPython.Hosting;
using Microsoft.Scripting.Hosting;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins;

public sealed class PythonCommand : Command
{
    private static readonly Regex AddReferenceCall = new(
        @"AddReference\s*\(\s*['""]([^'""]+)['""]",
        RegexOptions.Compiled);

    public required string ScriptPath { get; init; }

    public required string Method { get; init; }

    private ScriptScope? _scope;

    public override void PreCompile()
    {
        try
        {
            string code = File.ReadAllText(ScriptPath);
            string? deniedName = FindDeniedAddReference(code);
            if (deniedName is not null)
            {
                CompileError = $"Script calls clr.AddReference('{deniedName}') - not allowed. See docs/superpowers/specs/2026-08-30-python-plugin-scripting-design.md's Sandbox section.";
                return;
            }

            ScriptEngine engine = Python.CreateEngine();
            engine.Runtime.LoadAssembly(typeof(object).Assembly);
            engine.Runtime.LoadAssembly(typeof(Issue).Assembly);
            engine.Runtime.LoadAssembly(typeof(PluginGlobals).Assembly);

            ScriptScope scope = engine.CreateScope();
            ScriptSource source = engine.CreateScriptSourceFromString(code, Microsoft.Scripting.SourceCodeKind.File);
            source.Execute(scope);

            if (!scope.ContainsVariable(Method))
            {
                CompileError = $"Function '{Method}' not found in '{ScriptPath}'.";
                return;
            }

            _scope = scope;
        }
        catch (Exception ex)
        {
            CompileError = ex.Message;
            _scope = null;
        }
    }

    private static string? FindDeniedAddReference(string code)
    {
        foreach (Match match in AddReferenceCall.Matches(code))
        {
            string name = match.Groups[1].Value;
            if (PluginSandboxDenylist.IsDenied(name))
            {
                return name;
            }
        }

        return null;
    }

    protected override Task<object?> OnInvokeAsync(PluginGlobals globals)
    {
        if (_scope is null)
        {
            throw new InvalidOperationException($"Command '{Key}' has no compiled script (CompileError: {CompileError}).");
        }

        dynamic function = _scope.GetVariable(Method);
        object? result = (object?)function(globals);
        return Task.FromResult(result);
    }
}
