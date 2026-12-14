using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Transformation;

namespace Paperbunkr.App.Views;

public static class Shift
{
    public static readonly AttachedProperty<double> XProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("X", typeof(Shift));

    public static double GetX(Control control) => control.GetValue(XProperty);

    public static void SetX(Control control, double value) => control.SetValue(XProperty, value);

    static Shift()
    {
        XProperty.Changed.AddClassHandler<Control>((control, e) => control.RenderTransform =
            TransformOperations.Parse(string.Format(CultureInfo.InvariantCulture, "translate({0}px,0px)", e.GetNewValue<double>())));
    }
}
