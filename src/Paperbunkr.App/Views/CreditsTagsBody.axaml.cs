using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views;

public partial class CreditsTagsBody : UserControl
{
    public static readonly StyledProperty<bool> ShowCreditsProperty =
        AvaloniaProperty.Register<CreditsTagsBody, bool>(nameof(ShowCredits), true);

    public CreditsTagsBody() => InitializeComponent();

    public bool ShowCredits
    {
        get => GetValue(ShowCreditsProperty);
        set => SetValue(ShowCreditsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowCreditsProperty && CreditsBlock is not null)
        {
            CreditsBlock.IsVisible = change.GetNewValue<bool>();
        }
    }
}
