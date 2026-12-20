using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Views;

public partial class ReaderSettingsSheet : UserControl
{
    private readonly OverlayWindowController _overlayController;

    public ReaderSettingsSheet()
    {
        InitializeComponent();

        _overlayController = new OverlayWindowController(OverlayRoot, () => OverlayReference);
        Content = null;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsOpenProperty)
        {
            if (IsInline)
            {
                IsVisible = change.GetNewValue<bool>();
            }
            else
            {
                _overlayController.SetOpen(change.GetNewValue<bool>());
            }
        }
        else if (change.Property == IsInlineProperty && change.GetNewValue<bool>())
        {
            _overlayController.SetOpen(false);
            OverlayRoot.Width = double.NaN;
            OverlayRoot.Height = double.NaN;
            OverlayScrim.IsVisible = false;
            SheetCard.Width = double.NaN;
            SheetCard.HorizontalAlignment = HorizontalAlignment.Stretch;
            SheetCard.Margin = new Thickness(0);
            Content = OverlayRoot;
            IsVisible = IsOpen;
        }
        else if (change.Property == SheetBackgroundProperty || change.Property == SheetForegroundProperty)
        {
            var opaque = SheetBackground is ISolidColorBrush tint ? new SolidColorBrush(Color.FromRgb(tint.Color.R, tint.Color.G, tint.Color.B)) : null;
            Reader.BookThemePanelResources.Apply(SheetCard.Resources, opaque, SheetForeground);
        }
    }

    public static readonly StyledProperty<bool> IsInlineProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(IsInline));

    public bool IsInline
    {
        get => GetValue(IsInlineProperty);
        set => SetValue(IsInlineProperty, value);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _overlayController.SetOpen(false);
    }

    public static readonly IEnumerable<BookTheme> AllThemes = new[]
    {
        BookTheme.Light, BookTheme.Dark, BookTheme.Sepia,
        BookTheme.MatchAppSkin, BookTheme.OledBlack, BookTheme.HighContrast,
    };

    private static IReadOnlyList<string>? s_installedFonts;

    public static IReadOnlyList<string> InstalledFonts =>
        s_installedFonts ??= FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();

    public static readonly IEnumerable<BookTheme> PdfThemes = new[] { BookTheme.Light, BookTheme.Dark, BookTheme.Sepia };

    public static readonly StyledProperty<Layoutable?> OverlayReferenceProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, Layoutable?>(nameof(OverlayReference));

    public Layoutable? OverlayReference
    {
        get => GetValue(OverlayReferenceProperty);
        set => SetValue(OverlayReferenceProperty, value);
    }

    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(IsOpen));

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public static readonly StyledProperty<bool> HasTypographyControlsProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(HasTypographyControls), defaultValue: true);

    public bool HasTypographyControls
    {
        get => GetValue(HasTypographyControlsProperty);
        set => SetValue(HasTypographyControlsProperty, value);
    }

    public static readonly StyledProperty<BookReaderSettings?> SettingsProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, BookReaderSettings?>(nameof(Settings));

    public BookReaderSettings? Settings
    {
        get => GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    public static readonly StyledProperty<IEnumerable<BookTheme>?> ThemeOptionsProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, IEnumerable<BookTheme>?>(nameof(ThemeOptions));

    public IEnumerable<BookTheme>? ThemeOptions
    {
        get => GetValue(ThemeOptionsProperty);
        set => SetValue(ThemeOptionsProperty, value);
    }

    public static readonly StyledProperty<ICommand?> SetFontFamilyCommandProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, ICommand?>(nameof(SetFontFamilyCommand));

    public ICommand? SetFontFamilyCommand
    {
        get => GetValue(SetFontFamilyCommandProperty);
        set => SetValue(SetFontFamilyCommandProperty, value);
    }

    public static readonly StyledProperty<ICommand?> SetLineSpacingCommandProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, ICommand?>(nameof(SetLineSpacingCommand));

    public ICommand? SetLineSpacingCommand
    {
        get => GetValue(SetLineSpacingCommandProperty);
        set => SetValue(SetLineSpacingCommandProperty, value);
    }

    public static readonly StyledProperty<ICommand?> SetThemeCommandProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, ICommand?>(nameof(SetThemeCommand));

    public ICommand? SetThemeCommand
    {
        get => GetValue(SetThemeCommandProperty);
        set => SetValue(SetThemeCommandProperty, value);
    }

    public static readonly StyledProperty<bool> HasAutoHideToggleProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(HasAutoHideToggle));

    public bool HasAutoHideToggle
    {
        get => GetValue(HasAutoHideToggleProperty);
        set => SetValue(HasAutoHideToggleProperty, value);
    }

    public static readonly StyledProperty<bool> AutoHideToggleProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(AutoHideToggle), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public bool AutoHideToggle
    {
        get => GetValue(AutoHideToggleProperty);
        set => SetValue(AutoHideToggleProperty, value);
    }

    public static readonly StyledProperty<bool> HasReadingAidsProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(HasReadingAids));

    public bool HasReadingAids
    {
        get => GetValue(HasReadingAidsProperty);
        set => SetValue(HasReadingAidsProperty, value);
    }

    public static readonly StyledProperty<bool> RulerOnProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(RulerOn), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public bool RulerOn
    {
        get => GetValue(RulerOnProperty);
        set => SetValue(RulerOnProperty, value);
    }

    public static readonly StyledProperty<bool> HasSpeechProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(HasSpeech));

    public bool HasSpeech
    {
        get => GetValue(HasSpeechProperty);
        set => SetValue(HasSpeechProperty, value);
    }

    public static readonly StyledProperty<bool> SpeakOnProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(SpeakOn), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public bool SpeakOn
    {
        get => GetValue(SpeakOnProperty);
        set => SetValue(SpeakOnProperty, value);
    }

    public static readonly StyledProperty<string?> SpeechVoiceProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, string?>(nameof(SpeechVoice), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public string? SpeechVoice
    {
        get => GetValue(SpeechVoiceProperty);
        set => SetValue(SpeechVoiceProperty, value);
    }

    public static readonly StyledProperty<IEnumerable<string>?> SpeechVoicesProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, IEnumerable<string>?>(nameof(SpeechVoices));

    public IEnumerable<string>? SpeechVoices
    {
        get => GetValue(SpeechVoicesProperty);
        set => SetValue(SpeechVoicesProperty, value);
    }

    public static readonly StyledProperty<bool> LookUpOnlineProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(LookUpOnline), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public bool LookUpOnline
    {
        get => GetValue(LookUpOnlineProperty);
        set => SetValue(LookUpOnlineProperty, value);
    }

    public static readonly StyledProperty<bool> LayoutPagedProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(LayoutPaged));

    public bool LayoutPaged
    {
        get => GetValue(LayoutPagedProperty);
        set => SetValue(LayoutPagedProperty, value);
    }

    public static readonly StyledProperty<ICommand?> SetLayoutCommandProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, ICommand?>(nameof(SetLayoutCommand));

    public ICommand? SetLayoutCommand
    {
        get => GetValue(SetLayoutCommandProperty);
        set => SetValue(SetLayoutCommandProperty, value);
    }

    public static readonly StyledProperty<bool> AutoScrollOnProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, bool>(nameof(AutoScrollOn), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public bool AutoScrollOn
    {
        get => GetValue(AutoScrollOnProperty);
        set => SetValue(AutoScrollOnProperty, value);
    }

    public static readonly StyledProperty<IBrush?> SheetBackgroundProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, IBrush?>(nameof(SheetBackground));

    public IBrush? SheetBackground
    {
        get => GetValue(SheetBackgroundProperty);
        set => SetValue(SheetBackgroundProperty, value);
    }

    public static readonly StyledProperty<IBrush?> SheetForegroundProperty =
        AvaloniaProperty.Register<ReaderSettingsSheet, IBrush?>(nameof(SheetForeground));

    public IBrush? SheetForeground
    {
        get => GetValue(SheetForegroundProperty);
        set => SetValue(SheetForegroundProperty, value);
    }

    public event EventHandler<PointerPressedEventArgs>? ScrimPressed;

    private void OnScrimPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ScrimPressed?.Invoke(this, e);
        e.Handled = true;
    }
}
