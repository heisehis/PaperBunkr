using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views.Home;

public partial class CollectionHeroCard : UserControl
{
    public static readonly StyledProperty<ICommand?> OpenCommandProperty =
        AvaloniaProperty.Register<CollectionHeroCard, ICommand?>(nameof(OpenCommand));

    public static readonly StyledProperty<ICommand?> ContinueCommandProperty =
        AvaloniaProperty.Register<CollectionHeroCard, ICommand?>(nameof(ContinueCommand));

    public CollectionHeroCard()
    {
        InitializeComponent();
    }

    public ICommand? OpenCommand
    {
        get => GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    public ICommand? ContinueCommand
    {
        get => GetValue(ContinueCommandProperty);
        set => SetValue(ContinueCommandProperty, value);
    }
}
