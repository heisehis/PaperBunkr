using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Paperbunkr.App.Views;

public partial class ReaderListDrawer : UserControl
{
    private readonly OverlayWindowController _overlayController;

    public ReaderListDrawer()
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
            PanelCard.Width = double.NaN;
            PanelCard.HorizontalAlignment = HorizontalAlignment.Stretch;
            PanelCard.Margin = new Thickness(0);
            Content = OverlayRoot;
            IsVisible = IsOpen;
        }
        else if (change.Property == PanelBackgroundProperty || change.Property == PanelForegroundProperty)
        {
            Reader.BookThemePanelResources.Apply(PanelCard.Resources, PanelBackground, PanelForeground);
        }
    }

    public static readonly StyledProperty<bool> IsInlineProperty =
        AvaloniaProperty.Register<ReaderListDrawer, bool>(nameof(IsInline));

    public bool IsInline
    {
        get => GetValue(IsInlineProperty);
        set => SetValue(IsInlineProperty, value);
    }

    public static readonly StyledProperty<IBrush?> PanelBackgroundProperty =
        AvaloniaProperty.Register<ReaderListDrawer, IBrush?>(nameof(PanelBackground));

    public static readonly StyledProperty<IBrush?> PanelForegroundProperty =
        AvaloniaProperty.Register<ReaderListDrawer, IBrush?>(nameof(PanelForeground));

    public IBrush? PanelBackground
    {
        get => GetValue(PanelBackgroundProperty);
        set => SetValue(PanelBackgroundProperty, value);
    }

    public IBrush? PanelForeground
    {
        get => GetValue(PanelForegroundProperty);
        set => SetValue(PanelForegroundProperty, value);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _overlayController.SetOpen(false);
    }

    public static readonly StyledProperty<Layoutable?> OverlayReferenceProperty =
        AvaloniaProperty.Register<ReaderListDrawer, Layoutable?>(nameof(OverlayReference));

    public Layoutable? OverlayReference
    {
        get => GetValue(OverlayReferenceProperty);
        set => SetValue(OverlayReferenceProperty, value);
    }

    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<ReaderListDrawer, bool>(nameof(IsOpen));

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public static readonly StyledProperty<string?> HeaderTextProperty =
        AvaloniaProperty.Register<ReaderListDrawer, string?>(nameof(HeaderText));

    public string? HeaderText
    {
        get => GetValue(HeaderTextProperty);
        set => SetValue(HeaderTextProperty, value);
    }

    public static readonly StyledProperty<double> DrawerWidthProperty =
        AvaloniaProperty.Register<ReaderListDrawer, double>(nameof(DrawerWidth), defaultValue: 300);

    public double DrawerWidth
    {
        get => GetValue(DrawerWidthProperty);
        set => SetValue(DrawerWidthProperty, value);
    }

    public static readonly StyledProperty<bool> HasSearchBoxProperty =
        AvaloniaProperty.Register<ReaderListDrawer, bool>(nameof(HasSearchBox));

    public bool HasSearchBox
    {
        get => GetValue(HasSearchBoxProperty);
        set => SetValue(HasSearchBoxProperty, value);
    }

    public static readonly StyledProperty<string?> SearchBoxTextProperty =
        AvaloniaProperty.Register<ReaderListDrawer, string?>(nameof(SearchBoxText), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public string? SearchBoxText
    {
        get => GetValue(SearchBoxTextProperty);
        set => SetValue(SearchBoxTextProperty, value);
    }

    public static readonly StyledProperty<string?> SearchBoxWatermarkProperty =
        AvaloniaProperty.Register<ReaderListDrawer, string?>(nameof(SearchBoxWatermark));

    public string? SearchBoxWatermark
    {
        get => GetValue(SearchBoxWatermarkProperty);
        set => SetValue(SearchBoxWatermarkProperty, value);
    }

    public static readonly StyledProperty<object?> DrawerContentProperty =
        AvaloniaProperty.Register<ReaderListDrawer, object?>(nameof(DrawerContent));

    public object? DrawerContent
    {
        get => GetValue(DrawerContentProperty);
        set => SetValue(DrawerContentProperty, value);
    }

    public event EventHandler<PointerPressedEventArgs>? ScrimPressed;

    private void OnScrimPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        ScrimPressed?.Invoke(this, e);
        e.Handled = true;
    }
}
