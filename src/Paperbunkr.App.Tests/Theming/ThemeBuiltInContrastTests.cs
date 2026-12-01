using Avalonia.Media;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;

namespace Paperbunkr.App.Tests.Theming;

[Collection(nameof(AvaloniaTestCollection))]
public class ThemeBuiltInContrastTests
{
    public static TheoryData<string> BuiltInFamilies()
    {
        var data = new TheoryData<string>();
        foreach (string key in ThemeCatalog.BuiltInKeys)
        {
            data.Add(key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BuiltInFamilies))]
    public void EveryBuiltInVariant_MeetsTheContrastFloor(string familyKey)
    {
        var document = new ThemeCatalog().Load(familyKey) ?? throw new Xunit.Sdk.XunitException($"{familyKey} did not load");
        var failures = new List<string>();
        foreach (var variant in document.Variants)
        {
            var theme = ThemeResolver.Resolve(document, variant.Id);
            string key = document.ThemeKeyFor(variant);
            Color canvas = theme.Color("surface.canvas") ?? throw new Xunit.Sdk.XunitException($"{key}: no canvas colour");
            Color text = theme.Color("text.primary") ?? throw new Xunit.Sdk.XunitException($"{key}: no text colour");
            Color accent = theme.Color("action.primary") ?? throw new Xunit.Sdk.XunitException($"{key}: no accent colour");

            double textRatio = ThemeColorMath.ContrastRatio(text, canvas);
            double accentRatio = ThemeColorMath.ContrastRatio(accent, canvas);
            if (textRatio < 4.5)
            {
                failures.Add($"{key}: text {textRatio:0.00}:1 on its canvas, below 4.5:1");
            }

            if (accentRatio < 3.0)
            {
                failures.Add($"{key}: accent {accentRatio:0.00}:1 on its canvas, below 3:1");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }
}
