using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public sealed partial class AccentSwatchItem : ObservableObject
{
    public AccentSwatchItem(string hex) => Hex = hex;

    public string Hex { get; }

    public string AutomationName => $"Accent {Hex}";

    [ObservableProperty]
    private bool _isSelected;
}
