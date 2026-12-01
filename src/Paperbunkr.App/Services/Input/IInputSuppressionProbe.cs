using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Services.Input;

public interface IInputSuppressionProbe
{
    InputSuppression? GetActive(TopLevel? topLevel);
}

public sealed class AvaloniaInputSuppressionProbe : IInputSuppressionProbe
{
    public InputSuppression? GetActive(TopLevel? topLevel)
    {
        if (topLevel?.FocusManager?.GetFocusedElement() is not Visual focused)
        {
            return null;
        }

        for (Visual? visual = focused; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is IInputSuppressor suppressor)
            {
                return suppressor.Suppression;
            }

            if (visual is TextBox { } browsing && TextEntryMode.IsBrowsing(browsing))
            {
                return null;
            }

            if (visual is TextBox or AutoCompleteBox or NumericUpDown)
            {
                return InputSuppression.TextEntry;
            }
        }

        return null;
    }
}

public sealed class NoInputSuppressionProbe : IInputSuppressionProbe
{
    public static readonly NoInputSuppressionProbe Instance = new();

    public InputSuppression? GetActive(TopLevel? topLevel) => null;
}
