using System.Collections.Generic;

namespace Paperbunkr.App.Models;

public class ThemeDefinition
{
    public string Name { get; set; } = "Unnamed";

    public string Mode { get; set; } = "Dark";

    public string? Category { get; set; }

    public string? DefaultFontFamily { get; set; }

    public string WindowBackdrop { get; set; } = "None";

    public double? ScrollbarWidth { get; set; }

    public double? ScrollbarThumbOpacity { get; set; }

    public string[]? MatrixGlyphs { get; set; }

    public SkinColors Colors { get; set; } = new();

    public double SpacingUnit { get; set; } = 4;

    public double Radius { get; set; } = 7;

    public double RadiusSm { get; set; } = 5;

    public double RadiusLg { get; set; } = 14;

    public Dictionary<string, string> Icons { get; set; } = new();
}

public class SkinColors
{
    public string Bg { get; set; } = "#0A0B0D";
    public string Chrome { get; set; } = "#131519";
    public string Border { get; set; } = "#2A2E37";
    public string Text { get; set; } = "#ECE7DB";
    public string TextMuted { get; set; } = "#B3ADA0";
    public string TextFaint { get; set; } = "#77726A";
    public string Accent { get; set; } = "#C9803F";
    public string AccentText { get; set; } = "#E0995A";
    public string AccentSoft { get; set; } = "#29C9803F";
    public string Badge { get; set; } = "#D7AC4C";
    public string BadgeText { get; set; } = "#241505";
    public string Success { get; set; } = "#5FA889";

    public string ChartBlue { get; set; } = "#5B8DBE";
    public string ChartViolet { get; set; } = "#9B7EBD";

    public string Surface0 { get; set; } = "#000000";

    public string Surface1 { get; set; } = "#0A0B0D";

    public string Surface2 { get; set; } = "#131519";

    public string Surface3 { get; set; } = "#1B1E24";

    public string Glow { get; set; } = "#66E0995A";

    public string HeroGradientStart { get; set; } = "#00000000";

    public string HeroGradientEnd { get; set; } = "#FF000000";

    public string? EraPlatinum { get; set; }

    public string? EraGolden { get; set; }

    public string? EraSilver { get; set; }

    public string? EraBronze { get; set; }

    public string? EraModern { get; set; }
}
