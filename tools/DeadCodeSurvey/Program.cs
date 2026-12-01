using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

string repo = Path.GetFullPath(args[0]);
string outDir = args[1];
Directory.CreateDirectory(outDir);
string[] targets = { "Paperbunkr.Engine", "Paperbunkr.Common" };
string[] familyBases = { "ImageProvider", "StorageProvider", "XmlInfoProvider", "IComicBookValueMatcher", "ComicBookVirtualTagMatcher" };

var csprojs = new[] { "src", "tools" }
    .SelectMany(d => Directory.EnumerateFiles(Path.Combine(repo, d), "*.csproj", SearchOption.AllDirectories))
    .Where(p => !Regex.IsMatch(p, @"[\\/](bin|obj)[\\/]"))
    .ToList();
var projectDirs = csprojs.Select(p => Path.GetDirectoryName(p)!).ToList();

var tpa = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToList();
var tpaNames = tpa.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
var frameworkRefs = tpa.Where(IsManaged).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToList();

var projects = new List<Proj>();
foreach (var csproj in csprojs)
{
    string dir = Path.GetDirectoryName(csproj)!;
    string text = File.ReadAllText(csproj);
    string name = Regex.Match(text, "<AssemblyName>([^<]+)</AssemblyName>") is { Success: true } m ? m.Groups[1].Value : Path.GetFileNameWithoutExtension(csproj);
    if (name.Contains("Mobile.Android"))
    {
        continue;
    }

    var removes = Regex.Matches(text, "<Compile Remove=\"([^\"]+)\"").Select(x => x.Groups[1].Value.Replace('/', '\\')).ToList();
    var nested = projectDirs.Where(d => d != dir && d.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).ToList();
    var all = Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
        .Where(f => !Regex.IsMatch(f.Substring(dir.Length), @"[\\/](bin|obj)[\\/]"))
        .Where(f => !nested.Any(n => f.StartsWith(n + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
        .ToList();
    var includes = Regex.Matches(text, "<Compile Include=\"([^\"]+)\"").Select(x => x.Groups[1].Value.Replace('/', '\\')).Where(x => !x.StartsWith("..")).ToList();
    var removed = all.Where(f => removes.Any(r => Matches(Path.GetRelativePath(dir, f), r)) && !includes.Any(i => string.Equals(Path.GetRelativePath(dir, f), i, StringComparison.OrdinalIgnoreCase))).ToList();
    string kind = targets.Contains(name) ? "target"
        : Regex.IsMatch(name, "Tests|UiTests|Plugins\\.Testing|MinimalNative|ThrowingNative") ? "test"
        : name is "Paperbunkr.Benchmarks" or "Paperbunkr.ScrollHarness" || dir.Contains(Path.DirectorySeparatorChar + "tools" + Path.DirectorySeparatorChar) ? "dev"
        : "live";
    projects.Add(new Proj(name, dir, kind, all.Except(removed).ToList(), removed));
}

var targetProjects = projects.Where(p => p.Kind == "target").ToList();
var parseOptions = new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.None, SourceCodeKind.Regular, new[] { "NET", "NET8_0_OR_GREATER", "NET10_0_OR_GREATER", "WINDOWS" });

var interestingNames = new HashSet<string>(StringComparer.Ordinal);
foreach (var p in targetProjects)
{
    foreach (var f in p.Sources)
    {
        var root = CSharpSyntaxTree.ParseText(File.ReadAllText(f), parseOptions).GetRoot();
        foreach (var t in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
        {
            interestingNames.Add(t.Identifier.Text);
            if (t.Identifier.Text.EndsWith("Attribute"))
            {
                interestingNames.Add(t.Identifier.Text[..^"Attribute".Length]);
            }
        }

        foreach (var d in root.DescendantNodes().OfType<DelegateDeclarationSyntax>())
        {
            interestingNames.Add(d.Identifier.Text);
        }

        foreach (var alias in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
        {
            if (alias.Alias is { } a)
            {
                interestingNames.Add(a.Name.Identifier.Text);
            }
        }

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (method.ParameterList.Parameters.FirstOrDefault()?.Modifiers.Any(SyntaxKind.ThisKeyword) == true)
            {
                interestingNames.Add(method.Identifier.Text);
            }
        }
    }
}

var declared = new Dictionary<string, Decl>();
var edges = new Dictionary<string, HashSet<string>>();
var ancestors = new Dictionary<string, HashSet<string>>();
var rootsByKind = new Dictionary<string, HashSet<string>> { ["live"] = new(), ["dev"] = new(), ["test"] = new() };
var unresolvedTargetNames = new Dictionary<string, int>();

var pool = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
foreach (var p in projects.OrderBy(p => p.Name == "Paperbunkr.App" ? 0 : p.Name == "Paperbunkr.App.Tests" ? 1 : 2))
{
    if (FindBin(p) is not { } b)
    {
        continue;
    }

    foreach (var dll in Directory.EnumerateFiles(b, "*.dll"))
    {
        string fileName = Path.GetFileName(dll);
        if (!fileName.StartsWith("Paperbunkr", StringComparison.OrdinalIgnoreCase) && !fileName.StartsWith("MinimalNative") && !fileName.StartsWith("ThrowingNative")
            && !tpaNames.Contains(fileName) && !pool.ContainsKey(fileName) && IsManaged(dll))
        {
            pool[fileName] = dll;
        }
    }
}

string mvvmGen = Directory.EnumerateFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", "communitytoolkit.mvvm", "8.4.2", "analyzers", "dotnet", "roslyn5.0", "cs"), "*.dll").First(f => f.Contains("SourceGenerators"));
var generators = new Microsoft.CodeAnalysis.Diagnostics.AnalyzerFileReference(mvvmGen, new Loader()).GetGenerators(LanguageNames.CSharp).ToList();
Console.WriteLine($"MVVM generators: {generators.Count}");
var poolRefs = pool.Values.Select(v => (MetadataReference)MetadataReference.CreateFromFile(v)).ToList();

(CSharpCompilation Compilation, List<SyntaxTree> Trees) Compile(Proj p)
{
    string? bin = FindBin(p);
    var refs = new List<MetadataReference>(frameworkRefs);
    refs.AddRange(poolRefs);
    if (bin is not null)
    {
        foreach (var dll in Directory.EnumerateFiles(bin, "Paperbunkr*.dll"))
        {
            if (Path.GetFileNameWithoutExtension(dll) != p.Name && IsManaged(dll))
            {
                refs.Add(MetadataReference.CreateFromFile(dll));
            }
        }
    }

    var generated = Directory.Exists(Path.Combine(p.Dir, "obj"))
        ? Directory.EnumerateFiles(Path.Combine(p.Dir, "obj"), p.Name + ".GlobalUsings.g.cs", SearchOption.AllDirectories).Take(1).ToList()
        : new List<string>();
    var trees = p.Sources.Concat(generated).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parseOptions, f)).ToList();
    var compilation = CSharpCompilation.Create(p.Name, trees, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
    if (refs.Any(r => r.Display?.EndsWith("CommunityToolkit.Mvvm.dll", StringComparison.OrdinalIgnoreCase) == true) && p.Sources.Any(f => File.ReadAllText(f).Contains("CommunityToolkit.Mvvm")))
    {
        CSharpGeneratorDriver.Create(generators, parseOptions: parseOptions).RunGeneratorsAndUpdateCompilation(compilation, out var generatedCompilation, out _);
        compilation = (CSharpCompilation)generatedCompilation;
    }

    return (compilation, trees);
}

if (args.Contains("--members"))
{
    MemberSurvey.Run(projects, Compile, repo, outDir, targets);
    return;
}

foreach (var p in projects.OrderBy(p => p.Kind == "target" ? 0 : 1))
{
    var (compilation, trees) = Compile(p);
    if (args.Length > 2)
    {
        if (p.Name != args[2])
        {
            continue;
        }

        var errors = compilation.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error).ToList();
        Console.WriteLine($"{p.Name}: {errors.Count} errors, refs={compilation.References.Count()}");
        foreach (var g in errors.GroupBy(x => x.Id).OrderByDescending(g => g.Count()).Take(6))
        {
            Console.WriteLine($"  {g.Key} x{g.Count()}: {g.First().GetMessage()}");
        }

        return;
    }

    int bound = 0;
    foreach (var tree in trees)
    {
        var model = compilation.GetSemanticModel(tree);
        var root = tree.GetRoot();
        if (p.Kind == "target")
        {
            foreach (var decl in root.DescendantNodes().Where(n => n is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax))
            {
                if (model.GetDeclaredSymbol(decl) is not INamedTypeSymbol sym)
                {
                    continue;
                }

                string key = Key(sym);
                var span = decl.GetLocation().GetLineSpan();
                int lines = span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
                if (!declared.TryGetValue(key, out var d))
                {
                    declared[key] = d = new Decl(key, sym.Name, sym.ContainingType is not null ? Key(sym.ContainingType) : null, sym.IsAbstract, new List<(string, int)>());
                }

                d.Parts.Add((Path.GetRelativePath(repo, tree.FilePath), lines));
                var anc = ancestors.TryGetValue(key, out var a) ? a : ancestors[key] = new();
                for (var b = sym.BaseType; b is not null; b = b.BaseType)
                {
                    anc.Add(Key(b));
                }

                foreach (var i in sym.AllInterfaces)
                {
                    anc.Add(Key(i));
                }
            }
        }

        foreach (var node in root.DescendantNodes().OfType<SimpleNameSyntax>())
        {
            if (!interestingNames.Contains(node.Identifier.Text) || node.Ancestors().Any(n => n is UsingDirectiveSyntax))
            {
                continue;
            }

            bound++;
            var info = model.GetSymbolInfo(node);
            var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (TargetType(symbol) is not { } target)
            {
                if (symbol is null && p.Kind != "target")
                {
                    unresolvedTargetNames[node.Identifier.Text] = unresolvedTargetNames.GetValueOrDefault(node.Identifier.Text) + 1;
                }

                continue;
            }

            string targetKey = Key(target);
            if (p.Kind == "target")
            {
                var enclosing = node.Ancestors().FirstOrDefault(n => n is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax);
                if (enclosing is not null && model.GetDeclaredSymbol(enclosing) is INamedTypeSymbol owner)
                {
                    string ownerKey = Key(owner);
                    if (ownerKey != targetKey)
                    {
                        (edges.TryGetValue(ownerKey, out var set) ? set : edges[ownerKey] = new()).Add(targetKey);
                    }
                }
                else
                {
                    rootsByKind["live"].Add(targetKey);
                }
            }
            else
            {
                rootsByKind[p.Kind].Add(targetKey);
            }
        }
    }

    Console.WriteLine($"{p.Kind,-6} {p.Name,-45} files={p.Sources.Count,5} bound={bound,7} bin={(FindBin(p) is null ? "MISSING" : "ok")}");
}

foreach (var axaml in Directory.EnumerateFiles(Path.Combine(repo, "src"), "*.axaml", SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]")))
{
    string text = File.ReadAllText(axaml);
    foreach (Match ns in Regex.Matches(text, "xmlns:(\\w+)=\"using:(cYo\\.[^\"]+)\""))
    {
        foreach (Match use in Regex.Matches(text, "\\b" + ns.Groups[1].Value + ":(\\w+)"))
        {
            foreach (var key in declared.Keys.Where(k => k.EndsWith("|" + ns.Groups[2].Value + "." + use.Groups[1].Value)))
            {
                rootsByKind["live"].Add(key);
            }
        }
    }
}

HashSet<string> Reach(IEnumerable<string> roots)
{
    var seen = new HashSet<string>();
    var queue = new Queue<string>(roots);
    while (true)
    {
        while (queue.Count > 0)
        {
            string k = queue.Dequeue();
            if (!seen.Add(k))
            {
                continue;
            }

            if (edges.TryGetValue(k, out var next))
            {
                foreach (var n in next)
                {
                    queue.Enqueue(n);
                }
            }

            if (declared.TryGetValue(k, out var d) && d.Container is not null)
            {
                queue.Enqueue(d.Container);
            }
        }

        var familyAdds = declared.Values
            .Where(d => !seen.Contains(d.Key) && !d.IsAbstract && ancestors.TryGetValue(d.Key, out var anc)
                        && anc.Any(a => seen.Contains(a) && familyBases.Any(f => a.EndsWith("." + f) || a.Contains("." + f + "`"))))
            .Select(d => d.Key).ToList();
        if (familyAdds.Count == 0)
        {
            return seen;
        }

        foreach (var k in familyAdds)
        {
            queue.Enqueue(k);
        }
    }
}

var live = Reach(rootsByKind["live"]);
var withDev = Reach(rootsByKind["live"].Concat(rootsByKind["dev"]));
var withTests = Reach(rootsByKind["live"].Concat(rootsByKind["dev"]).Concat(rootsByKind["test"]));
string Status(string k) => live.Contains(k) ? "live" : withDev.Contains(k) ? "dev-only" : withTests.Contains(k) ? "test-only" : "dead";

var rows = declared.Values.Select(d => new
{
    d.Key,
    Assembly = d.Key.Split('|')[0],
    Type = d.Key.Split('|')[1],
    Status = Status(d.Key),
    Nested = d.Container is not null,
    Files = d.Parts.Select(x => x.Item1).Distinct().ToList(),
    Lines = d.Parts.Sum(x => x.Item2),
}).ToList();

var fileRows = targetProjects.SelectMany(p => p.Sources).Select(f =>
{
    string rel = Path.GetRelativePath(repo, f);
    var top = rows.Where(r => !r.Nested && r.Files.Contains(rel)).ToList();
    string status = top.Count == 0 ? "no-types" : top.All(r => r.Status == "dead") ? "dead" : top.All(r => r.Status is "dead" or "test-only") ? "test-only" : top.All(r => r.Status != "live") ? "dev/test-only" : top.Any(r => r.Status != "live") ? "mixed" : "live";
    return new { File = rel, Lines = File.ReadAllLines(f).Length, Status = status, DeadTypes = top.Where(r => r.Status != "live").Select(r => r.Type + " (" + r.Status + ")").ToList() };
}).ToList();
var removedFiles = targetProjects.SelectMany(p => p.Removed).Select(f => new { File = Path.GetRelativePath(repo, f), Lines = File.ReadAllLines(f).Length }).ToList();

File.WriteAllText(Path.Combine(outDir, "types.json"), JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllText(Path.Combine(outDir, "files.json"), JsonSerializer.Serialize(fileRows, new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllText(Path.Combine(outDir, "removed.json"), JsonSerializer.Serialize(removedFiles, new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllText(Path.Combine(outDir, "unresolved.json"), JsonSerializer.Serialize(unresolvedTargetNames.OrderByDescending(x => x.Value).Take(60), new JsonSerializerOptions { WriteIndented = true }));

var sb = new StringBuilder();
foreach (var asm in targets)
{
    var f = fileRows.Where(r => r.File.Contains(asm + Path.DirectorySeparatorChar)).ToList();
    sb.AppendLine($"{asm}: {f.Count} files / {f.Sum(x => x.Lines)} lines");
    foreach (var g in f.GroupBy(x => x.Status).OrderBy(g => g.Key))
    {
        sb.AppendLine($"   {g.Key,-14} {g.Count(),5} files {g.Sum(x => x.Lines),7} lines");
    }

    var t = rows.Where(r => r.Assembly == asm).ToList();
    sb.AppendLine($"   types: {t.Count} total; " + string.Join(", ", t.GroupBy(r => r.Status).Select(g => $"{g.Key} {g.Count()}")));
}

sb.AppendLine($"never compiled (Compile Remove): {removedFiles.Count} files / {removedFiles.Sum(x => x.Lines)} lines");
sb.AppendLine($"roots: live {rootsByKind["live"].Count}, dev {rootsByKind["dev"].Count}, test {rootsByKind["test"].Count}");
File.WriteAllText(Path.Combine(outDir, "summary.txt"), sb.ToString());
Console.WriteLine(sb);

static bool IsManaged(string path)
{
    try
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        return pe.HasMetadata;
    }
    catch
    {
        return false;
    }
}

static bool Matches(string relative, string pattern)
{
    if (pattern.Contains("**"))
    {
        return relative.StartsWith(pattern[..pattern.IndexOf("**", StringComparison.Ordinal)], StringComparison.OrdinalIgnoreCase);
    }

    return string.Equals(relative, pattern, StringComparison.OrdinalIgnoreCase);
}

string? FindBin(Proj p)
{
    foreach (string config in new[] { "Debug", "Release" })
    {
        string root = Path.Combine(p.Dir, "bin", config);
        if (!Directory.Exists(root))
        {
            continue;
        }

        var found = Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
            .Prepend(root)
            .FirstOrDefault(d => File.Exists(Path.Combine(d, p.Name + ".dll")) || File.Exists(Path.Combine(d, p.Name + ".exe")));
        if (found is not null)
        {
            return found;
        }
    }

    return null;
}

static string Key(INamedTypeSymbol t)
{
    t = t.OriginalDefinition;
    var parts = new List<string>();
    for (var c = t; c is not null; c = c.ContainingType)
    {
        parts.Insert(0, c.MetadataName);
    }

    string ns = t.ContainingNamespace is { IsGlobalNamespace: false } n ? n.ToDisplayString() + "." : "";
    return (t.ContainingAssembly?.Name ?? "?") + "|" + ns + string.Join("+", parts);
}

INamedTypeSymbol? TargetType(ISymbol? symbol)
{
    INamedTypeSymbol? type = symbol switch
    {
        INamedTypeSymbol n => n,
        IMethodSymbol m => (m.ReducedFrom ?? m).ContainingType,
        IAliasSymbol a => a.Target as INamedTypeSymbol,
        null => null,
        _ => symbol.ContainingType,
    };
    return type is not null && targets.Contains(type.ContainingAssembly?.Name) ? type : null;
}

sealed class Loader : Microsoft.CodeAnalysis.IAnalyzerAssemblyLoader
{
    public void AddDependencyLocation(string fullPath) { }
    public System.Reflection.Assembly LoadFromPath(string fullPath) => System.Reflection.Assembly.LoadFrom(fullPath);
}

record Proj(string Name, string Dir, string Kind, List<string> Sources, List<string> Removed);
record Decl(string Key, string Name, string? Container, bool IsAbstract, List<(string, int)> Parts);
