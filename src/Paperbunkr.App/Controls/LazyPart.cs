using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Paperbunkr.App.Controls;

public sealed class LazyPart : Decorator
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<LazyPart, bool>(nameof(IsActive));

    public static readonly StyledProperty<IDataTemplate?> ContentTemplateProperty =
        AvaloniaProperty.Register<LazyPart, IDataTemplate?>(nameof(ContentTemplate));

    static LazyPart()
    {
        IsActiveProperty.Changed.AddClassHandler<LazyPart>((part, _) => part.Sync());
        ContentTemplateProperty.Changed.AddClassHandler<LazyPart>((part, _) =>
        {
            part.Child = null;
            part.Sync();
        });
    }

    public LazyPart()
    {
        SetCurrentValue(IsVisibleProperty, false);
    }

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public IDataTemplate? ContentTemplate
    {
        get => GetValue(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    private void Sync()
    {
        if (!IsActive)
        {
            Child = null;
            SetCurrentValue(IsVisibleProperty, false);
            return;
        }

        if (Child is null && ContentTemplate is { } template)
        {
            Child = template.Build(DataContext);
        }

        SetCurrentValue(IsVisibleProperty, Child is not null);
    }
}
