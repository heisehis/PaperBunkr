using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.Mobile.Services;

public static class FontScale
{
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
