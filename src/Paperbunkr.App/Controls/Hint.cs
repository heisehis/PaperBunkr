using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Controls;

public static class Hint
{
    public static readonly AttachedProperty<string?> TipProperty =
        AvaloniaProperty.RegisterAttached<Control, Control, string?>("Tip");

    public static readonly AttachedProperty<string?> ActionIdProperty =
        AvaloniaProperty.RegisterAttached<Control, Control, string?>("ActionId");

    static Hint()
    {
        TipProperty.Changed.AddClassHandler<Control>((control, _) => Refresh(control));
        ActionIdProperty.Changed.AddClassHandler<Control>((control, _) => Refresh(control));
    }

    public static string? GetTip(Control control) => control.GetValue(TipProperty);

    public static void SetTip(Control control, string? value) => control.SetValue(TipProperty, value);

    public static string? GetActionId(Control control) => control.GetValue(ActionIdProperty);

    public static void SetActionId(Control control, string? value) => control.SetValue(ActionIdProperty, value);

    public static void Refresh(Control control)
    {
        string? name = GetTip(control);
        if (string.IsNullOrEmpty(name))
        {
            return;
        }

        string? key = GetActionId(control) is { } id ? ShortcutHints.Text(id) : null;
        ToolTip.SetTip(control, key is null ? name : Build(name, key));
    }

    public static Control Build(string name, string key)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
        var cap = new Border { VerticalAlignment = VerticalAlignment.Center };
        cap.Classes.Add("keyCap");
        cap.Child = new TextBlock { Text = key, Classes = { "pbTextCaption" } };
        panel.Children.Add(cap);
        return panel;
    }
}
