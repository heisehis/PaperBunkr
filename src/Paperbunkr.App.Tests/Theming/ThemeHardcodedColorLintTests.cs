using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Tests.Theming;

public partial class ThemeHardcodedColorLintTests
{
    [GeneratedRegex("#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})(?![0-9A-Fa-f])")]
    private static partial Regex HexColor();

    [Fact]
    public void NoViewGainsAHardcodedColour()
    {
        string appRoot = AppRoot();
        var actual = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(appRoot, "*.axaml", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(appRoot, file).Replace('\\', '/');
            if (relative.StartsWith("bin/", StringComparison.Ordinal) || relative.StartsWith("obj/", StringComparison.Ordinal))
            {
                continue;
            }

            int count = HexColor().Matches(StripComments(File.ReadAllText(file))).Count;
            if (count > 0)
            {
                actual[relative] = count;
            }
        }

        string baselinePath = Path.Combine(TestFolder(), "Goldens", "hardcoded-colors.json");
        if (Environment.GetEnvironmentVariable("PB_UPDATE_GOLDENS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(baselinePath)!);
            File.WriteAllText(baselinePath, JsonSerializer.Serialize(actual, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }

        Assert.True(File.Exists(baselinePath), $"No baseline. Run once with PB_UPDATE_GOLDENS=1 to create {baselinePath}.");
        var baseline = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(baselinePath))!;

        var regressions = actual
            .Where(pair => pair.Value > baseline.GetValueOrDefault(pair.Key))
            .Select(pair => $"{pair.Key}: {pair.Value} colour literals (baseline {baseline.GetValueOrDefault(pair.Key)})")
            .ToList();

        Assert.True(regressions.Count == 0,
            "These views gained hardcoded colours. Use a Pb* token (DynamicResource) so the colour follows the theme:" + Environment.NewLine + string.Join(Environment.NewLine, regressions));
    }

    private static string StripComments(string xaml) => Regex.Replace(xaml, "<!--.*?-->", string.Empty, RegexOptions.Singleline);

    private static string TestFolder([CallerFilePath] string caller = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(caller)!, ".."));

    private static string AppRoot() => Path.GetFullPath(Path.Combine(TestFolder(), "..", "Paperbunkr.App"));
}
