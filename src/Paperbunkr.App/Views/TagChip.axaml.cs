using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views;

public partial class TagChip : UserControl
{
    public static readonly StyledProperty<bool> ShowParentProperty =
        AvaloniaProperty.Register<TagChip, bool>(nameof(ShowParent));

    public TagChip() => InitializeComponent();

    public bool ShowParent
    {
        get => GetValue(ShowParentProperty);
        set => SetValue(ShowParentProperty, value);
    }
}
