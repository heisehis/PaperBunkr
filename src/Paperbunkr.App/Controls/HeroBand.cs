using System.Collections;
using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Controls;

public class HeroBand : ContentControl
{
    public static readonly StyledProperty<IEnumerable?> CoverKeysProperty =
        AvaloniaProperty.Register<HeroBand, IEnumerable?>(nameof(CoverKeys));

    public IEnumerable? CoverKeys
    {
        get => GetValue(CoverKeysProperty);
        set => SetValue(CoverKeysProperty, value);
    }
}
