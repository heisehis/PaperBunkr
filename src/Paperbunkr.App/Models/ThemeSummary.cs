using Avalonia.Media;

namespace Paperbunkr.App.Models;

public partial class ThemeSummary : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public string Key { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _isActive;

    public string Mode { get; init; } = "Dark";

    public required IBrush BackgroundBrush { get; init; }

    public required IBrush ChromeBrush { get; init; }

    public required IBrush AccentBrush { get; init; }

    public required IBrush SurfaceBrush { get; init; }

    public required IBrush TextMutedBrush { get; init; }

    public string Group { get; init; } = "Dark";

    public IBrush? ChromeSurfaceBrush { get; init; }

    public IBrush? Surface1Brush { get; init; }

    public IBrush? BorderBrush { get; init; }

    public IBrush? TextBrush { get; init; }

    public IBrush? AccentTextBrush { get; init; }

    public IBrush? BadgeBrush { get; init; }

    public IBrush? SuccessBrush { get; init; }

    public IBrush? ChartBlueBrush { get; init; }

    public IBrush? ChartVioletBrush { get; init; }

    public double TextContrast { get; init; }

    public double AccentContrast { get; init; }

    public string TextContrastText => FormatContrast(TextContrast);

    public string AccentContrastText => FormatContrast(AccentContrast);

    public bool TextContrastOk => TextContrast >= 4.5;

    public bool AccentContrastOk => AccentContrast >= 4.5;

    public string ModeLabel => string.Equals(Mode, "Light", System.StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";

    public string Subtitle => $"{ModeLabel} theme";

    public string TextContrastAutomationName => $"Text contrast {TextContrastText.Replace(":1", " to 1")}, {(TextContrastOk ? "passes" : "below the 4.5 to 1 target")}";

    public string AccentContrastAutomationName => $"Accent contrast {AccentContrastText.Replace(":1", " to 1")}, {(AccentContrastOk ? "passes" : "below the 4.5 to 1 target")}";

    public string FamilyKey { get; init; } = string.Empty;

    public string FamilyId { get; init; } = string.Empty;

    public string FamilyName { get; init; } = string.Empty;

    public string VariantId { get; init; } = Paperbunkr.App.Theming.ThemeDocument.DefaultVariantId;

    public string VariantName { get; init; } = string.Empty;

    public int VariantCount { get; init; } = 1;

    public Paperbunkr.App.Theming.ThemeVariantKind VariantKind { get; init; }

    public bool HasVariants => VariantCount > 1;

    public bool IsLegacy { get; init; }

    public bool IsBuiltIn { get; init; }

    public bool IsInstalled => !IsBuiltIn;

    public bool IsGalleryHidden => VariantKind == Paperbunkr.App.Theming.ThemeVariantKind.Oled && VariantCount > 1 && !IsActive;

    public IBrush? CanvasBrush { get; init; }

    public IBrush? NavigationBrush { get; init; }

    public Avalonia.CornerRadius TileRadius { get; init; } = new(5);

    public Avalonia.CornerRadius ButtonRadius { get; init; } = new(5);

    public Avalonia.CornerRadius MiniRadius => Scaled(TileRadius.TopLeft, 0.4, 3);

    public Avalonia.CornerRadius MiniButtonRadius => Scaled(ButtonRadius.TopLeft, 0.4, 3);

    private static Avalonia.CornerRadius Scaled(double radius, double factor, double max) => new(System.Math.Min(radius * factor, max));

    public IBrush? ButtonForegroundBrush { get; init; }

    public FontFamily HeadingFontFamily { get; init; } = FontFamily.Default;

    public System.Collections.Generic.IReadOnlyList<string> Warnings { get; init; } = System.Array.Empty<string>();

    public bool HasWarnings => Warnings.Count > 0;

    public string WarningSummary => Warnings.Count == 1 ? "1 contrast note" : $"{Warnings.Count} contrast notes";

    private static string FormatContrast(double ratio) => ratio.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ":1";
}

public sealed partial class ThemeGallerySegment : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public ThemeGallerySegment(string key, string title)
    {
        Key = key;
        Title = title;
    }

    public string Key { get; }

    public string Title { get; }

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(Label), nameof(AutomationName))]
    private int _count;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _isSelected;

    public string Label => $"{Title} · {Count}";

    public string AutomationName => Count == 1 ? $"{Title}, 1 theme" : $"{Title}, {Count} themes";
}
