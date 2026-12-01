using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

static class MemberSurvey
{
    private static readonly HashSet<string> ConventionNames = new(StringComparer.Ordinal)
    {
        "Dispose", "DisposeAsync", "GetEnumerator", "GetAsyncEnumerator", "GetAwaiter", "GetResult", "OnCompleted", "Deconstruct", "Main",
        "Add", "Equals", "GetHashCode", "ToString", "CompareTo", "Clone", "GetPinnableReference",
        "Select", "SelectMany", "Where", "Join", "GroupJoin", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "GroupBy", "Cast",
        "GetObjectData", "ReadXml", "WriteXml", "GetSchema",
    };

    private static readonly string[] KeepFiles = { "MetronInfo.cs", "ExtendedStringComparer.cs", "ExtendedStringComparison.cs", "MobiHeaderReader.cs", "PalmDbReader.cs" };

    public static void Run(List<Proj> projects, Func<Proj, (CSharpCompilation Compilation, List<SyntaxTree> Trees)> compile, string repo, string outDir, string[] targets)
    {
        var literals = CollectStringLiterals(repo);
        var candidates = new Dictionary<string, Candidate>();
        var candidateNames = new HashSet<string>(StringComparer.Ordinal);
        var excludedNames = new Dictionary<string, int>();

        foreach (var p in projects.Where(p => p.Kind == "target"))
        {
            var (compilation, trees) = compile(p);
            foreach (var tree in trees.Where(t => p.Sources.Contains(t.FilePath)))
            {
                if (KeepFiles.Contains(Path.GetFileName(tree.FilePath)))
                {
                    continue;
                }

                var model = compilation.GetSemanticModel(tree);
                foreach (var decl in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    if (model.GetDeclaredSymbol(decl) is not IMethodSymbol m)
                    {
                        continue;
                    }

                    string? reason = Excluded(m, literals);
                    if (reason is not null)
                    {
                        excludedNames[reason] = excludedNames.GetValueOrDefault(reason) + 1;
                        continue;
                    }

                    string key = Key(m);
                    var span = decl.GetLocation().GetLineSpan();
                    candidates[key] = new Candidate(key, m.ContainingType.ToDisplayString() + "." + m.Name, Path.GetRelativePath(repo, tree.FilePath),
                        span.StartLinePosition.Line + 1, span.EndLinePosition.Line + 1, m.DeclaredAccessibility.ToString());
                    candidateNames.Add(m.Name);
                }
            }
        }

        Console.WriteLine($"candidates: {candidates.Count}; excluded: " + string.Join(", ", excludedNames.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")));

        var edges = new Dictionary<string, HashSet<string>>();
        var roots = new Dictionary<string, HashSet<string>> { ["live"] = new(), ["dev"] = new(), ["test"] = new() };
        foreach (var p in projects.OrderBy(p => p.Kind == "target" ? 0 : 1))
        {
            var (compilation, trees) = compile(p);
            int bound = 0;
            foreach (var tree in trees)
            {
                var model = compilation.GetSemanticModel(tree);
                foreach (var node in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
                {
                    if (!candidateNames.Contains(node.Identifier.Text))
                    {
                        continue;
                    }

                    bound++;
                    var info = model.GetSymbolInfo(node);
                    var symbols = info.Symbol is not null ? new[] { info.Symbol } : info.CandidateSymbols.ToArray();
                    foreach (var symbol in symbols.OfType<IMethodSymbol>())
                    {
                        string key = Key(symbol);
                        if (!candidates.ContainsKey(key))
                        {
                            continue;
                        }

                        string? owner = p.Kind == "target" ? OwnerKey(node, model, candidates) : null;
                        if (owner is not null)
                        {
                            if (owner != key)
                            {
                                (edges.TryGetValue(owner, out var set) ? set : edges[owner] = new()).Add(key);
                            }
                        }
                        else
                        {
                            roots[p.Kind == "target" ? "live" : p.Kind].Add(key);
                        }
                    }
                }
            }

            Console.WriteLine($"{p.Kind,-6} {p.Name,-45} bound={bound,7}");
        }

        HashSet<string> Reach(IEnumerable<string> start)
        {
            var seen = new HashSet<string>();
            var queue = new Queue<string>(start);
            while (queue.Count > 0)
            {
                string k = queue.Dequeue();
                if (seen.Add(k) && edges.TryGetValue(k, out var next))
                {
                    foreach (var n in next)
                    {
                        queue.Enqueue(n);
                    }
                }
            }

            return seen;
        }

        var live = Reach(roots["live"]);
        var withDev = Reach(roots["live"].Concat(roots["dev"]));
        var withTests = Reach(roots["live"].Concat(roots["dev"]).Concat(roots["test"]));
        var rows = candidates.Values
            .Select(c => c with { Status = live.Contains(c.Key) ? "live" : withDev.Contains(c.Key) ? "dev-only" : withTests.Contains(c.Key) ? "test-only" : "dead" })
            .OrderBy(c => c.File).ThenBy(c => c.StartLine)
            .ToList();
        File.WriteAllText(Path.Combine(outDir, "methods.json"), JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));

        foreach (var g in rows.GroupBy(r => r.Status).OrderBy(g => g.Key))
        {
            Console.WriteLine($"{g.Key,-10} {g.Count(),5} methods {g.Sum(r => r.EndLine - r.StartLine + 1),7} lines");
        }

        foreach (var asm in targets)
        {
            var dead = rows.Where(r => r.Status == "dead" && r.File.Contains(asm + Path.DirectorySeparatorChar)).ToList();
            Console.WriteLine($"{asm}: {dead.Count} dead methods, {dead.Sum(r => r.EndLine - r.StartLine + 1)} lines, in {dead.Select(r => r.File).Distinct().Count()} files");
        }
    }

    private static string? Excluded(IMethodSymbol m, HashSet<string> literals)
    {
        if (m.MethodKind != MethodKind.Ordinary) return "kind";
        if (m.IsOverride || m.IsVirtual || m.IsAbstract) return "virtual/override";
        if (m.IsExtern) return "extern";
        if (m.PartialDefinitionPart is not null || m.PartialImplementationPart is not null) return "partial";
        if (m.GetAttributes().Length > 0) return "attributed";
        if (m.ExplicitInterfaceImplementations.Length > 0) return "interface";
        if (m.ContainingType.TypeKind == TypeKind.Interface) return "interface";
        if (m.ContainingType.AllInterfaces.SelectMany(i => i.GetMembers()).Any(im => SymbolEqualityComparer.Default.Equals(m.ContainingType.FindImplementationForInterfaceMember(im), m))) return "interface";
        if (ConventionNames.Contains(m.Name) || m.Name.StartsWith("ShouldSerialize", StringComparison.Ordinal) || m.Name.StartsWith("Reset", StringComparison.Ordinal)) return "convention";
        if (literals.Contains(m.Name)) return "named in a string";
        return null;
    }

    private static string? OwnerKey(SyntaxNode node, SemanticModel model, Dictionary<string, Candidate> candidates)
    {
        var method = node.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (method is not null && model.GetDeclaredSymbol(method) is IMethodSymbol m)
        {
            var nearestMember = node.Ancestors().OfType<MemberDeclarationSyntax>().First();
            if (nearestMember == method && candidates.ContainsKey(Key(m)))
            {
                return Key(m);
            }
        }

        return null;
    }

    private static string Key(IMethodSymbol m) => ((m.ReducedFrom ?? m).OriginalDefinition).GetDocumentationCommentId() ?? m.ToDisplayString();

    private static HashSet<string> CollectStringLiterals(string repo)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dir in new[] { "src", "tools", "sample-plugins" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(repo, dir), "*.*", SearchOption.AllDirectories))
            {
                if (Regex.IsMatch(file, @"[\\/](bin|obj)[\\/]") || !Regex.IsMatch(file, @"\.(cs|csx|py|axaml|xml|json)$", RegexOptions.IgnoreCase))
                {
                    continue;
                }

                string text = File.ReadAllText(file);
                if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".csx", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var token in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantTokens())
                    {
                        if (token.IsKind(SyntaxKind.StringLiteralToken) || token.IsKind(SyntaxKind.InterpolatedStringTextToken))
                        {
                            foreach (Match w in Regex.Matches(token.ValueText, @"[A-Za-z_][A-Za-z0-9_]*"))
                            {
                                names.Add(w.Value);
                            }
                        }
                    }
                }
                else
                {
                    foreach (Match w in Regex.Matches(text, @"[A-Za-z_][A-Za-z0-9_]*"))
                    {
                        names.Add(w.Value);
                    }
                }
            }
        }

        return names;
    }
}

record Candidate(string Key, string Name, string File, int StartLine, int EndLine, string Access, string Status = "");
