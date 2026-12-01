using Avalonia.Controls;
using Avalonia.Media;

namespace Paperbunkr.App.Views.Reader;

public static class BookThemePanelResources
{
    public static void Apply(IResourceDictionary resources, IBrush? background, IBrush? foreground)
    {
        if (background is not ISolidColorBrush bg || foreground is not ISolidColorBrush fg)
        {
            return;
        }

        var page = Color.FromRgb(bg.Color.R, bg.Color.G, bg.Color.B);
        var ink = fg.Color;
        IBrush Ink(byte alpha) => new SolidColorBrush(Color.FromArgb(alpha, ink.R, ink.G, ink.B));

        resources["PbChromeBrush"] = new SolidColorBrush(page);
        resources["PbSurface1Brush"] = new SolidColorBrush(page);
        resources["PbSurface2Brush"] = Ink(0x0F);
        resources["PbSurface3Brush"] = Ink(0x1A);
        resources["PbBorderBrush"] = Ink(0x2E);
        resources["PbTextBrush"] = new SolidColorBrush(ink);
        resources["PbTextMutedBrush"] = Ink(0xC0);
        resources["PbTextFaintBrush"] = Ink(0x80);
    }

    public static IBrush PanelBackground(Paperbunkr.Data.Entities.BookTheme theme) => Models.BookThemeBrushes.ContentBackground(theme);
}
