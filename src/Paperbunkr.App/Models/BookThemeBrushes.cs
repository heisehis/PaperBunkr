using System;
using Avalonia;
using Avalonia.Media;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public static class BookThemeBrushes
{
    private static readonly Color LegacyMatchAppPage = Color.Parse("#14161B");
    private static readonly Color LegacyMatchAppText = Color.Parse("#ECE7DB");

    internal static Func<(Color Page, Color Text)?> AppColors { get; set; } = ReadAppColors;

    internal static (Color Page, Color Text)? ReadAppColors()
    {
        var resources = Application.Current?.Resources;
        if (resources is not null
            && resources.TryGetResource("PbReaderPageColor", null, out var page) && page is Color pageColor
            && resources.TryGetResource("PbReaderPageTextColor", null, out var text) && text is Color textColor)
        {
            return (pageColor, textColor);
        }

        return null;
    }

    private static Color MatchAppPage => AppColors()?.Page ?? LegacyMatchAppPage;

    private static Color MatchAppText => AppColors()?.Text ?? LegacyMatchAppText;

    public static IBrush ContentBackground(BookTheme theme) => theme switch
    {
        BookTheme.Light => Brushes.White,
        BookTheme.Dark => new SolidColorBrush(Color.Parse("#1C1C1C")),
        BookTheme.Sepia => new SolidColorBrush(Color.Parse("#F2E6CE")),
        BookTheme.OledBlack => Brushes.Black,
        BookTheme.HighContrast => Brushes.Black,
        _ => new SolidColorBrush(MatchAppPage),
    };

    public static IBrush ContentForeground(BookTheme theme) => theme switch
    {
        BookTheme.Light => new SolidColorBrush(Color.Parse("#1A1A1A")),
        BookTheme.Dark => new SolidColorBrush(Color.Parse("#E0E0E0")),
        BookTheme.Sepia => new SolidColorBrush(Color.Parse("#3A2F22")),
        BookTheme.OledBlack => new SolidColorBrush(Color.Parse("#E0E0E0")),
        BookTheme.HighContrast => Brushes.White,
        _ => new SolidColorBrush(MatchAppText),
    };

    public static IBrush ChromeBackground(BookTheme theme) => theme switch
    {
        BookTheme.Light => new SolidColorBrush(Color.Parse("#CCFFFFFF")),
        BookTheme.Dark => new SolidColorBrush(Color.Parse("#CC1C1C1C")),
        BookTheme.Sepia => new SolidColorBrush(Color.Parse("#CCF2E6CE")),
        BookTheme.OledBlack => new SolidColorBrush(Color.Parse("#CC000000")),
        BookTheme.HighContrast => new SolidColorBrush(Color.Parse("#CC000000")),
        _ => new SolidColorBrush(Color.FromArgb(0xCC, MatchAppPage.R, MatchAppPage.G, MatchAppPage.B)),
    };

    public static IBrush ChromeForeground(BookTheme theme) => ContentForeground(theme);
}
