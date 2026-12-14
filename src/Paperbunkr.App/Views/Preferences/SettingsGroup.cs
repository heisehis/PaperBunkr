using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Views.Preferences;

public class SettingsGroup : ItemsControl
{
    public static readonly StyledProperty<string?> HeaderProperty =
        AvaloniaProperty.Register<SettingsGroup, string?>(nameof(Header));

    public static readonly StyledProperty<string?> StepProperty =
        AvaloniaProperty.Register<SettingsGroup, string?>(nameof(Step));

    public string? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string? Step
    {
        get => GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }
}
