using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views.EntityPages;

public enum EntityTileShape { Portrait, Squircle }

public partial class EntityTile : UserControl
{
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<EntityTile, ICommand?>(nameof(Command));

    public static readonly StyledProperty<object?> CommandParameterProperty =
        AvaloniaProperty.Register<EntityTile, object?>(nameof(CommandParameter));

    public static readonly StyledProperty<EntityTileShape> ShapeProperty =
        AvaloniaProperty.Register<EntityTile, EntityTileShape>(nameof(Shape));

    public EntityTile()
    {
        InitializeComponent();
        ApplyShape();
    }

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public EntityTileShape Shape
    {
        get => GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShapeProperty) ApplyShape();
        if (change.Property == CommandParameterProperty || change.Property == DataContextProperty) if (Cell is not null) Cell.CommandParameter = CommandParameter ?? DataContext;
    }

    private void ApplyShape() => Art?.Classes.Set("squircle", Shape == EntityTileShape.Squircle);
}
