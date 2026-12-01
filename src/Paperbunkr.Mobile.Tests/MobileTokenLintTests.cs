using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Paperbunkr.Mobile.Tests;

/// <summary>
/// Design-language lint for the mobile shell (foundation step 4, extended in UI plan step 1.3): colours only through tokens,
/// radii only through DynamicResource tokens, both palettes complete, type only through the pbText* classes, no text glyphs as
/// icons, a name on every icon-only button, one icon system. The desktop's XamlConsistencyLintTests can't see these files.
/// </summary>
public partial class MobileTokenLintTests
{
    private static string MobileProjectDirectory([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "Paperbunkr.Mobile"));

    private static IEnumerable<string> AxamlFiles() =>
        Directory.EnumerateFiles(MobileProjectDirectory(), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    // #RGB, #ARGB, #RRGGBB, #AARRGGBB inside an attribute value or element text.
    [GeneratedRegex(@"[""'>]\s*#(?:[0-9A-Fa-f]{3,4}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})\b")]
    private static partial Regex HexColour();

    [GeneratedRegex(@"CornerRadius=""(?!\{DynamicResource |\{TemplateBinding CornerRadius\})([^""]*)""")]
    private static partial Regex LiteralCornerRadius();

    [Fact]
    public void The_lint_actually_finds_the_mobile_views()
    {
        var files = AxamlFiles().Select(Path.GetFileName).ToList();
        Assert.Contains("MainView.axaml", files);
        Assert.Contains("MobileTokens.axaml", files);
    }

    [Fact]
    public void No_hex_colours_outside_MobileTokens()
    {
        var offenders = AxamlFiles()
            .Where(f => Path.GetFileName(f) != "MobileTokens.axaml")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
            .Where(x => HexColour().IsMatch(x.line))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {x.line.Trim()}")
            .ToList();
        Assert.True(offenders.Count == 0, "Hex colours outside MobileTokens.axaml:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void Hex_check_would_catch_a_colour()
    {
        Assert.Matches(HexColour(), "<Border Background=\"#FF0000\" />");
        Assert.Matches(HexColour(), "<Color x:Key=\"X\">#29C9803F</Color>");
        Assert.DoesNotMatch(HexColour(), "<Border Background=\"{DynamicResource PbSurface1Brush}\" />");
    }

    [Fact]
    public void Corner_radii_use_DynamicResource_tokens_except_hairlines()
    {
        var offenders = AxamlFiles()
            .Where(f => Path.GetFileName(f) != "MobileTokens.axaml")
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
            .SelectMany(x => LiteralCornerRadius().Matches(x.line).Select(m => (x.f, x.i, value: m.Groups[1].Value)))
            .Where(x => x.value.Split(',').Any(v => !double.TryParse(v.Trim(), out var d) || d > 2))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: CornerRadius=\"{x.value}\"")
            .ToList();
        Assert.True(offenders.Count == 0, "Literal corner radii (use {DynamicResource PbRadius*}):\n" + string.Join("\n", offenders));
    }


    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static IEnumerable<string> ViewFiles() =>
        AxamlFiles().Where(f => f.Contains($"{Path.DirectorySeparatorChar}Views{Path.DirectorySeparatorChar}"));

    private static string StylesFile(string name) => Path.Combine(MobileProjectDirectory(), "Styles", name);

    [Fact]
    public void Both_palettes_define_exactly_the_same_keys()
    {
        var doc = XDocument.Load(StylesFile("MobileTokens.axaml"));
        var dictionaries = doc.Descendants().Where(e => e.Name.LocalName == "ResourceDictionary" && e.Attribute(X + "Key") is not null)
            .ToDictionary(e => e.Attribute(X + "Key")!.Value, e => e.Elements().Select(c => c.Attribute(X + "Key")?.Value).OfType<string>().ToHashSet());

        Assert.True(dictionaries.ContainsKey("Dark") && dictionaries.ContainsKey("Light"));
        Assert.Empty(dictionaries["Dark"].Except(dictionaries["Light"]));
        Assert.Empty(dictionaries["Light"].Except(dictionaries["Dark"]));
        Assert.Contains("PbDangerBrush", dictionaries["Light"]);
        Assert.Contains("PbOnScrimTextBrush", dictionaries["Light"]);
    }

    [Fact]
    public void Views_set_type_only_through_the_pbText_classes()
    {
        var offenders = ViewFiles()
            .SelectMany(f => XDocument.Load(f).Descendants().Select(e => (f, e)))
            .SelectMany(x => x.e.Attributes()
                .Where(a => a.Name.LocalName is "FontSize" or "FontWeight" or "FontFamily" or "FontStyle")
                .Select(a => $"{Path.GetFileName(x.f)}: <{x.e.Name.LocalName} {a.Name.LocalName}=\"{a.Value}\">"))
            .ToList();
        Assert.True(offenders.Count == 0, "Type set outside the pbText* classes:\n" + string.Join("\n", offenders));

        var unclassed = ViewFiles()
            .SelectMany(f => XDocument.Load(f).Descendants().Where(e => e.Name.LocalName == "TextBlock").Select(e => (f, e)))
            .Where(x => !(x.e.Attribute("Classes")?.Value ?? "").Split(' ').Any(c => c.StartsWith("pbText", StringComparison.Ordinal)))
            .Select(x => $"{Path.GetFileName(x.f)}: <TextBlock Text=\"{x.e.Attribute("Text")?.Value}\">")
            .ToList();
        Assert.True(unclassed.Count == 0, "TextBlocks without a pbText* class:\n" + string.Join("\n", unclassed));
    }

    // Arrows, technical symbols, geometric shapes, dingbats, misc symbols, the private-use area (icon fonts), fullwidth plus,
    // multiplication sign.
    [GeneratedRegex(@"[←-⇿⌀-⏿■-➿⬀-⯿-＋×]")]
    private static partial Regex GlyphIcon();

    [Fact]
    public void No_text_glyphs_as_icons()
    {
        var offenders = ViewFiles().Append(StylesFile("MobileControls.axaml"))
            .SelectMany(f => XDocument.Load(f).Descendants().Select(e => (f, e)))
            .SelectMany(x => x.e.Attributes().Where(a => a.Name.LocalName is "Text" or "Content").Select(a => (x.f, a.Value)))
            .Where(x => GlyphIcon().IsMatch(x.Value))
            .Select(x => $"{Path.GetFileName(x.f)}: \"{x.Value}\"")
            .ToList();
        Assert.True(offenders.Count == 0, "Text glyphs used as icons (use controls:PbIcon):\n" + string.Join("\n", offenders));
        Assert.Matches(GlyphIcon(), "✕");
        Assert.DoesNotMatch(GlyphIcon(), "Can't reach this file");
    }

    private static bool IsIconOnly(XElement button)
    {
        if ((button.Attribute("Classes")?.Value ?? "").Split(' ').Contains("iconButton"))
            return true;
        var children = button.Elements().Where(c => !c.Name.LocalName.Contains('.')).ToList();
        return button.Attribute("Content") is null && children.Count == 1 && children[0].Name.LocalName == "PbIcon";
    }

    [Fact]
    public void Icon_only_buttons_have_an_accessible_name()
    {
        var offenders = ViewFiles().Append(StylesFile("MobileControls.axaml"))
            .SelectMany(f => XDocument.Load(f).Descendants().Where(e => e.Name.LocalName == "Button").Select(e => (f, e)))
            .Where(x => IsIconOnly(x.e) && x.e.Attributes().All(a => a.Name.LocalName != "AutomationProperties.Name"))
            .Select(x => $"{Path.GetFileName(x.f)}: <Button Classes=\"{x.e.Attribute("Classes")?.Value}\">")
            .ToList();
        Assert.True(offenders.Count == 0, "Icon-only buttons without AutomationProperties.Name:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void One_icon_system_and_every_icon_key_exists()
    {
        var csproj = File.ReadAllText(Path.Combine(MobileProjectDirectory(), "Paperbunkr.Mobile.csproj"));
        Assert.DoesNotContain("FluentIcons", csproj);
        Assert.Empty(AxamlFiles().Where(f => File.ReadAllText(f).Contains("using:FluentIcons", StringComparison.Ordinal)));

        var defined = XDocument.Load(StylesFile("MobileIcons.axaml")).Root!.Elements()
            .Select(e => e.Attribute(X + "Key")?.Value).OfType<string>().ToHashSet();
        Assert.True(defined.Count >= 20, $"{defined.Count} icons");
        var missing = AxamlFiles()
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\{StaticResource (PbIcon[A-Za-z]+)\}").Select(m => (f, key: m.Groups[1].Value)))
            .Where(x => !x.key.StartsWith("PbIconSize", StringComparison.Ordinal) && !defined.Contains(x.key))
            .Select(x => $"{Path.GetFileName(x.f)}: {x.key}")
            .ToList();
        Assert.True(missing.Count == 0, "Icon keys not in MobileIcons.axaml:\n" + string.Join("\n", missing));
        foreach (var tabIcon in new[] { "PbIconHome", "PbIconLibrary", "PbIconList", "PbIconInsights" })
            Assert.Contains(tabIcon + "Filled", defined); // the selected tab's variant
    }
}
