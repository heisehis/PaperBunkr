using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins.Tests;

public sealed class PluginSandboxTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-sandbox-" + Guid.NewGuid().ToString("N"));

    public PluginSandboxTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private CSharpCommand Compile(string code)
    {
        string script = Path.Combine(_dir, "s.csx");
        File.WriteAllText(script, code);
        var cmd = new CSharpCommand
        {
            PluginKey = "sandbox",
            Hook = PluginHooks.Startup,
            Key = "sandbox.s",
            Name = "s",
            ScriptPath = script,
        };
        cmd.PreCompile();
        return cmd;
    }

    [Fact]
    public void Script_ReferencingSmartListQueryBuilderByName_FailsToCompile()
    {
        var cmd = Compile("return typeof(Paperbunkr.Data.SmartLists.SmartListQueryBuilder).Name;");
        Assert.True(cmd.IsBroken);
        Assert.NotNull(cmd.CompileError);
    }

    [Fact]
    public void Script_ReferencingContinuityResolverByName_FailsToCompile()
    {
        var cmd = Compile("return typeof(Paperbunkr.Data.Metadata.ContinuityResolver).Name;");
        Assert.True(cmd.IsBroken);
        Assert.NotNull(cmd.CompileError);
    }

    [Fact]
    public void Script_OpeningItsOwnPaperbunkrDbContext_FailsToCompile()
    {
        var cmd = Compile("""
            var ctx = new Paperbunkr.Data.PaperbunkrDbContext(null);
            return ctx.Issues.Count();
            """);
        Assert.True(cmd.IsBroken);
        Assert.NotNull(cmd.CompileError);
    }

    [Fact]
    public void Script_UsingHashRToPullInEntityFrameworkCore_FailsToCompile()
    {
        var cmd = Compile("""
            #r "Microsoft.EntityFrameworkCore"
            return typeof(Microsoft.EntityFrameworkCore.DbContext).Name;
            """);
        Assert.True(cmd.IsBroken);
        Assert.NotNull(cmd.CompileError);
    }

    [Fact]
    public void Script_with_editor_hash_r_lines_for_the_api_assemblies_still_compiles()
    {
        var cmd = Compile("""
            #r "C:\nowhere\Paperbunkr.Plugins.Abstractions.dll"
            #r "D:\also\nowhere\Paperbunkr.Data.dll"
            return Environment.App.GetLibraryBooks().Count();
            """);
        Assert.False(cmd.IsBroken, cmd.CompileError);
    }

    [Fact]
    public void Script_naming_a_denied_assembly_by_a_lookalike_path_still_fails()
    {
        var cmd = Compile("""
            #r "C:\nowhere\Microsoft.EntityFrameworkCore.dll"
            return typeof(Microsoft.EntityFrameworkCore.DbContext).Name;
            """);
        Assert.True(cmd.IsBroken);
    }

    [Fact]
    public void Script_UsingOnlyTheCuratedSurface_StillCompiles()
    {
        var cmd = Compile("return Environment.App.GetLibraryBooks().Count();");
        Assert.False(cmd.IsBroken);
        Assert.Null(cmd.CompileError);
    }
}
