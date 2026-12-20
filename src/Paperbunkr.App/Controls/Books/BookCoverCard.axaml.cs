using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls.Books;

public partial class BookCoverCard : UserControl
{
    public const double DefaultCoverWidth = 128;

    public static readonly StyledProperty<double> CoverWidthProperty =
        AvaloniaProperty.Register<BookCoverCard, double>(nameof(CoverWidth), DefaultCoverWidth);

    public static readonly StyledProperty<double> CoverHeightProperty =
        AvaloniaProperty.Register<BookCoverCard, double>(nameof(CoverHeight), DefaultCoverWidth * 1.5);

    public static readonly StyledProperty<ICommand?> ClickCommandProperty =
        AvaloniaProperty.Register<BookCoverCard, ICommand?>(nameof(ClickCommand));

    public static readonly StyledProperty<ICommand?> SelectCommandProperty =
        AvaloniaProperty.Register<BookCoverCard, ICommand?>(nameof(SelectCommand));

    public static readonly StyledProperty<ICommand?> PreviewCommandProperty =
        AvaloniaProperty.Register<BookCoverCard, ICommand?>(nameof(PreviewCommand));

    public static readonly StyledProperty<ICommand?> ReadCommandProperty =
        AvaloniaProperty.Register<BookCoverCard, ICommand?>(nameof(ReadCommand));

    public static readonly StyledProperty<bool> ForceSelectionVisibleProperty =
        AvaloniaProperty.Register<BookCoverCard, bool>(nameof(ForceSelectionVisible));

    public static readonly StyledProperty<bool> ShowCaptionsProperty =
        AvaloniaProperty.Register<BookCoverCard, bool>(nameof(ShowCaptions), true);

    public BookCoverCard()
    {
        InitializeComponent();
        CardButton.PointerMoved += OnCardPointerMoved;
        CardButton.PointerEntered += OnCardPointerMoved;
        CardButton.PointerExited += (_, _) => Art.ClearValue(RenderTransformProperty);
    }

    private void OnCardPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!MotionPolicy.AllowsMotion(MotionRole.Hover) || DataContext is not BookCardSample { CoverImage: not null }
            || Art.Bounds.Width <= 0 || Art.Bounds.Height <= 0)
        {
            return;
        }

        var point = e.GetPosition(Art);
        double x = Math.Clamp(point.X / Art.Bounds.Width, 0, 1);
        double y = Math.Clamp(point.Y / Art.Bounds.Height, 0, 1);
        Art.RenderTransform = DataContext is BookCardSample { HasTeaser: true }
            ? new Rotate3DTransform((0.5 - y) * 4, -32, 0, -Art.Bounds.Width / 2, 0, 0, 900)
            : new Rotate3DTransform((0.5 - y) * 8, (x - 0.5) * 12, 0, 0, 0, 0, 700);
    }

    public double CoverWidth
    {
        get => GetValue(CoverWidthProperty);
        set => SetValue(CoverWidthProperty, value);
    }

    public double CoverHeight
    {
        get => GetValue(CoverHeightProperty);
        private set => SetValue(CoverHeightProperty, value);
    }

    public ICommand? ClickCommand
    {
        get => GetValue(ClickCommandProperty);
        set => SetValue(ClickCommandProperty, value);
    }

    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    public ICommand? PreviewCommand
    {
        get => GetValue(PreviewCommandProperty);
        set => SetValue(PreviewCommandProperty, value);
    }

    public ICommand? ReadCommand
    {
        get => GetValue(ReadCommandProperty);
        set => SetValue(ReadCommandProperty, value);
    }

    public bool ForceSelectionVisible
    {
        get => GetValue(ForceSelectionVisibleProperty);
        set => SetValue(ForceSelectionVisibleProperty, value);
    }

    public bool ShowCaptions
    {
        get => GetValue(ShowCaptionsProperty);
        set => SetValue(ShowCaptionsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CoverWidthProperty)
        {
            CoverHeight = CoverWidth * 1.5;
        }
    }
}
