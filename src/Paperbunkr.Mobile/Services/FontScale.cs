using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.Mobile.Services;

/// <summary>
/// Android's font-size setting (design §4 Type: "text follows Android's font-size setting"). Avalonia's Android backend scales
/// layout by display density only, so the head passes <c>Configuration.FontScale</c> here at start and on every configuration
/// change, and the type tokens (<c>PbFontSize*</c>, read by the type classes through DynamicResource) are set to the desktop scale
/// times that factor. At 1.0 the tokens are exactly the desktop's 10/11/12/13/15/18/22.
/// </summary>
public static class FontScale
{
    /// <summary>The desktop type scale (AppTokens.axaml / MobileTokens.axaml).</summary>
    public static readonly IReadOnlyDictionary<string, double> BaseSizes = new Dictionary<string, double>
    {
        ["PbFontSizeOverline"] = 10,
        ["PbFontSizeCaption"] = 11,
        ["PbFontSizeMeta"] = 12,
        ["PbFontSizeBody"] = 13,
        ["PbFontSizeSection"] = 15,
        ["PbFontSizeTitle"] = 18,
        ["PbFontSizeHeading"] = 22,
    };

    public static double Current { get; private set; } = 1.0;

    public static void Apply(Application application, double scale)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (double.IsNaN(scale) || scale <= 0)
            scale = 1.0;
        scale = Math.Clamp(scale, 0.5, 3.0);
        Current = scale;
        foreach (var (key, size) in BaseSizes)
            application.Resources[key] = Math.Round(size * scale, 2);
    }
}
