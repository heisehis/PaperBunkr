using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FluentIcons.Common;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Controls;

public enum MarkFamily
{
    Service,
    Publisher,
    Format,
    AgeRating,
    Language,

    ReadingStatus,

    ScanGroup,
}

public class BrandMark : TemplatedControl
{
    public static readonly StyledProperty<MarkFamily> FamilyProperty =
        AvaloniaProperty.Register<BrandMark, MarkFamily>(nameof(Family));

    public static readonly StyledProperty<string?> ValueProperty =
        AvaloniaProperty.Register<BrandMark, string?>(nameof(Value));

    public static readonly StyledProperty<int?> YearProperty =
        AvaloniaProperty.Register<BrandMark, int?>(nameof(Year));

    public static readonly StyledProperty<int?> MonthProperty =
        AvaloniaProperty.Register<BrandMark, int?>(nameof(Month));

    public static readonly StyledProperty<bool> EnsureContrastProperty =
        AvaloniaProperty.Register<BrandMark, bool>(nameof(EnsureContrast));

    public static readonly StyledProperty<double> MaxMarkWidthProperty =
        AvaloniaProperty.Register<BrandMark, double>(nameof(MaxMarkWidth), defaultValue: double.PositiveInfinity);

    public static readonly DirectProperty<BrandMark, double> MarkHeightProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, double>(nameof(MarkHeight), o => o._markHeight);

    public static readonly StyledProperty<bool> ShowTextProperty =
        AvaloniaProperty.Register<BrandMark, bool>(nameof(ShowText), defaultValue: true);

    public static readonly StyledProperty<bool> TextFallbackProperty =
        AvaloniaProperty.Register<BrandMark, bool>(nameof(TextFallback), defaultValue: true);

    public static readonly StyledProperty<double> MarkSizeProperty =
        AvaloniaProperty.Register<BrandMark, double>(nameof(MarkSize), defaultValue: 16d);

    public static readonly DirectProperty<BrandMark, IImage?> ImageSourceProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, IImage?>(nameof(ImageSource), o => o._imageSource);

    public static readonly DirectProperty<BrandMark, Symbol> GlyphProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, Symbol>(nameof(Glyph), o => o._glyph);

    public static readonly DirectProperty<BrandMark, string?> LabelProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, string?>(nameof(Label), o => o._label);

    public static readonly DirectProperty<BrandMark, IBrush?> GlyphBrushProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, IBrush?>(nameof(GlyphBrush), o => o._glyphBrush);

    public static readonly DirectProperty<BrandMark, IBrush?> ChipBackgroundProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, IBrush?>(nameof(ChipBackground), o => o._chipBackground);

    public static readonly DirectProperty<BrandMark, MarkKind> ResolvedKindProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, MarkKind>(nameof(ResolvedKind), o => o._kind);

    public static readonly DirectProperty<BrandMark, bool> ShowLabelProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(ShowLabel), o => o._showLabel);

    public static readonly DirectProperty<BrandMark, bool> IsImageProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsImage), o => o._isImage);

    public static readonly DirectProperty<BrandMark, bool> IsRasterProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsRaster), o => o._isRaster);

    public static readonly DirectProperty<BrandMark, bool> IsPlatedImageProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsPlatedImage), o => o._isPlatedImage);

    public static readonly DirectProperty<BrandMark, bool> IsBareImageProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsBareImage), o => o._isBareImage);

    public static readonly DirectProperty<BrandMark, IBrush?> PlateBrushProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, IBrush?>(nameof(PlateBrush), o => o._plateBrush);

    public static readonly DirectProperty<BrandMark, bool> IsGlyphProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsGlyph), o => o._isGlyph);

    public static readonly DirectProperty<BrandMark, bool> IsChipProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsChip), o => o._isChip);

    public static readonly DirectProperty<BrandMark, bool> IsPlainTextProperty =
        AvaloniaProperty.RegisterDirect<BrandMark, bool>(nameof(IsPlainText), o => o._isPlainText);

    private IImage? _imageSource;
    private Symbol _glyph;
    private string? _label;
    private IBrush? _chipBackground;
    private IBrush? _glyphBrush;
    private MarkKind _kind = MarkKind.None;
    private bool _showLabel;
    private bool _isImage;
    private bool _isGlyph;
    private bool _isRaster;
    private double _markHeight = 16d;
    private bool _isPlatedImage;
    private bool _isBareImage;
    private IBrush? _plateBrush;
    private bool _isChip;
    private bool _isPlainText;

    public MarkFamily Family { get => GetValue(FamilyProperty); set => SetValue(FamilyProperty, value); }
    public string? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int? Year { get => GetValue(YearProperty); set => SetValue(YearProperty, value); }
    public int? Month { get => GetValue(MonthProperty); set => SetValue(MonthProperty, value); }
    public bool EnsureContrast { get => GetValue(EnsureContrastProperty); set => SetValue(EnsureContrastProperty, value); }
    public double MaxMarkWidth { get => GetValue(MaxMarkWidthProperty); set => SetValue(MaxMarkWidthProperty, value); }
    public double MarkHeight => _markHeight;
    public bool ShowText { get => GetValue(ShowTextProperty); set => SetValue(ShowTextProperty, value); }
    public bool TextFallback { get => GetValue(TextFallbackProperty); set => SetValue(TextFallbackProperty, value); }
    public double MarkSize { get => GetValue(MarkSizeProperty); set => SetValue(MarkSizeProperty, value); }

    public IImage? ImageSource => _imageSource;
    public Symbol Glyph => _glyph;
    public string? Label => _label;
    public IBrush? ChipBackground => _chipBackground;
    public IBrush? GlyphBrush => _glyphBrush;
    public MarkKind ResolvedKind => _kind;
    public bool ShowLabel => _showLabel;
    public bool IsImage => _isImage;
    public bool IsGlyph => _isGlyph;
    public bool IsRaster => _isRaster;
    public bool IsPlatedImage => _isPlatedImage;
    public bool IsBareImage => _isBareImage;
    public IBrush? PlateBrush => _plateBrush;
    public bool IsChip => _isChip;
    public bool IsPlainText => _isPlainText;

    static BrandMark()
    {
        AffectsMeasure<BrandMark>(ResolvedKindProperty, ImageSourceProperty, LabelProperty, MarkHeightProperty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == FamilyProperty || change.Property == ValueProperty || change.Property == EnsureContrastProperty || change.Property == MaxMarkWidthProperty || change.Property == YearProperty || change.Property == MonthProperty ||
            change.Property == MarkSizeProperty || change.Property == ShowTextProperty || change.Property == TextFallbackProperty ||
            change.Property == ForegroundProperty)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        MarkSpec spec = Family switch
        {
            MarkFamily.Service => MarkResolver.Instance.ResolveService(Value),
            MarkFamily.Publisher => MarkResolver.Instance.ResolvePublisher(Value, Year, Month),
            MarkFamily.Format => MarkResolver.Instance.ResolveFormat(Value),
            MarkFamily.AgeRating => MarkResolver.Instance.ResolveAgeRating(Value),
            MarkFamily.Language => MarkResolver.Instance.ResolveLanguage(Value),
            MarkFamily.ReadingStatus => MarkResolver.Instance.ResolveReadingStatus(Value),
            MarkFamily.ScanGroup => MarkResolver.Instance.ResolveScanGroup(Value),
            _ => MarkSpec.None,
        };

        SetAndRaise(ResolvedKindProperty, ref _kind, spec.Kind);
        Symbol glyph = spec.Glyph ?? default;
        SetAndRaise(GlyphProperty, ref _glyph, glyph);

        SetAndRaise(IsImageProperty, ref _isImage, spec.Kind is MarkKind.SvgAsset or MarkKind.Flag);
        SetAndRaise(IsGlyphProperty, ref _isGlyph, spec.Kind is MarkKind.Glyph);
        SetAndRaise(IsRasterProperty, ref _isRaster, spec.Kind is MarkKind.Raster);
        SetAndRaise(IsChipProperty, ref _isChip, spec.Kind is MarkKind.LetterMark);
        SetAndRaise(IsPlainTextProperty, ref _isPlainText,
            TextFallback && spec.Kind is MarkKind.Text or MarkKind.None && !string.IsNullOrWhiteSpace(spec.Text ?? Value));

        string? label = spec.Kind switch
        {
            MarkKind.LetterMark => spec.Text,
            MarkKind.Glyph => spec.Text,
            MarkKind.Text or MarkKind.None => spec.Text ?? Value,
            _ => Value,
        };
        SetAndRaise(LabelProperty, ref _label, label);

        SetAndRaise(ShowLabelProperty, ref _showLabel,
            ShowText && spec.Kind is MarkKind.SvgAsset or MarkKind.Flag or MarkKind.Glyph or MarkKind.Raster);

        IBrush? bg = TryBrush(spec.Background);
        SetAndRaise(ChipBackgroundProperty, ref _chipBackground, bg);

        IBrush? glyphBrush = spec.Kind is MarkKind.Glyph ? (TryBrush(spec.Foreground) ?? Foreground) : null;
        SetAndRaise(GlyphBrushProperty, ref _glyphBrush, glyphBrush);

        IImage? image = null;
        IBrush? svgPlate = null;
        if (spec.Kind is MarkKind.SvgAsset or MarkKind.Flag && spec.AssetPath is { } path)
        {
            int px = Math.Max(64, (int)Math.Round(MarkSize * 4));
            bool plateSvg = EnsureContrast && Family == MarkFamily.Publisher && spec.Kind is MarkKind.SvgAsset;
            Color? tint = spec.Foreground == MarkResolver.ThemeTint && !plateSvg
                ? (Foreground as ISolidColorBrush)?.Color ?? Colors.White
                : null;
            image = SvgMarkRenderer.Render(path, px, tint);
            if (plateSvg)
            {
                svgPlate = SvgMarkRenderer.PlateOf(image as Bitmap) switch
                {
                    IconPlate.Light => LightPlate,
                    IconPlate.Dark => DarkPlate,
                    _ => null,
                };
            }
        }

        IBrush? plate = svgPlate;
        if (spec.Kind is MarkKind.Raster && spec.AssetPath is { } rasterPath)
        {
            if (PublisherIconBitmaps.Load(rasterPath) is { } icon)
            {
                image = icon.Bitmap;
                plate = icon.Plate switch
                {
                    IconPlate.Light => LightPlate,
                    IconPlate.Dark => DarkPlate,
                    _ => null,
                };
            }
        }

        SetAndRaise(ImageSourceProperty, ref _imageSource, image);
        SetAndRaise(MarkHeightProperty, ref _markHeight, FitHeight(image, MarkSize, MaxMarkWidth));
        SetAndRaise(PlateBrushProperty, ref _plateBrush, plate);
        SetAndRaise(IsPlatedImageProperty, ref _isPlatedImage, spec.Kind is MarkKind.Raster || (spec.Kind is MarkKind.SvgAsset && plate is not null));
        SetAndRaise(IsBareImageProperty, ref _isBareImage, spec.Kind is MarkKind.SvgAsset or MarkKind.Flag && !_isPlatedImage);

        AutomationProperties.SetName(this, spec.Text ?? Value ?? string.Empty);
    }

    private static readonly IBrush LightPlate = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse("#F3F3F5"));
    private static readonly IBrush DarkPlate = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse("#1C1C20"));

    internal static double FitHeight(IImage? image, double markSize, double maxWidth)
    {
        if (image is null || double.IsInfinity(maxWidth) || maxWidth <= 0)
        {
            return markSize;
        }

        Size size = image.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return markSize;
        }

        return Math.Min(markSize, maxWidth * size.Height / size.Width);
    }

    private static IBrush? TryBrush(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex[0] != '#')
        {
            return null;
        }

        try
        {
            return new SolidColorBrush(Color.Parse(hex));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
