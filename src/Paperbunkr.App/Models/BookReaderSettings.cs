using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class BookReaderSettings : ObservableObject
{
    public const double MinFontSize = 12;
    public const double MaxFontSize = 28;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LineHeightPixels))]
    private double _fontSize = 17;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResolvedFontFamily))]
    private BookFontFamilyOption _fontFamilyOption = BookFontFamilyOption.Serif;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LineHeightMultiplier))]
    [NotifyPropertyChangedFor(nameof(LineHeightPixels))]
    private BookLineSpacingOption _lineSpacing = BookLineSpacingOption.Normal;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Background))]
    [NotifyPropertyChangedFor(nameof(Foreground))]
    private BookTheme _theme = BookTheme.MatchAppSkin;

    [ObservableProperty]
    private double _characterSpacing;

    [ObservableProperty]
    private double _wordSpacing;

    [ObservableProperty]
    private double _paragraphSpacing = 10;

    [ObservableProperty]
    private double _pageMargin = 40;

    [ObservableProperty]
    private bool _justify;

    [ObservableProperty]
    private bool _hyphenate;

    [ObservableProperty]
    private bool _usePublisherStyles;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResolvedFontFamily))]
    private string? _customFont;

    public FontFamily ResolvedFontFamily => FontFamilyOption switch
    {
        BookFontFamilyOption.Custom when !string.IsNullOrWhiteSpace(CustomFont) => FontFamily.Parse($"{CustomFont},Georgia,Cambria,serif"),
        BookFontFamilyOption.Sans => FontFamily.Parse("Segoe UI,Arial,sans-serif"),
        BookFontFamilyOption.Mono => FontFamily.Parse("Consolas,monospace"),
        BookFontFamilyOption.OpenDyslexic => FontFamily.Parse("OpenDyslexic,Georgia,Cambria,serif"),
        _ => FontFamily.Parse("Georgia,Cambria,serif"),
    };

    public double LineHeightMultiplier => LineSpacing switch
    {
        BookLineSpacingOption.Compact => 1.3,
        BookLineSpacingOption.Relaxed => 1.9,
        _ => 1.6,
    };

    public double LineHeightPixels => FontSize * LineHeightMultiplier;

    public IBrush Background => BookThemeBrushes.ContentBackground(Theme);

    public IBrush Foreground => BookThemeBrushes.ContentForeground(Theme);
}
