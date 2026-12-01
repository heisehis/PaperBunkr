using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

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

    public static readonly StyledProperty<bool> ForceSelectionVisibleProperty =
        AvaloniaProperty.Register<BookCoverCard, bool>(nameof(ForceSelectionVisible));

    public static readonly StyledProperty<bool> ShowCaptionsProperty =
        AvaloniaProperty.Register<BookCoverCard, bool>(nameof(ShowCaptions), true);

    public BookCoverCard() => InitializeComponent();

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
