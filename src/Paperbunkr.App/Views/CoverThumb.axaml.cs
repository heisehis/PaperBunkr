using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views;

public partial class CoverThumb : UserControl
{
    public static readonly StyledProperty<string?> CoverKeyProperty =
        AvaloniaProperty.Register<CoverThumb, string?>(nameof(CoverKey));

    public CoverThumb()
    {
        InitializeComponent();
    }

    public string? CoverKey
    {
        get => GetValue(CoverKeyProperty);
        set => SetValue(CoverKeyProperty, value);
    }
}
