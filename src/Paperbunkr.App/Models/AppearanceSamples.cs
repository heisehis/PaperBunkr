using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public sealed partial class GlowTierSample : ObservableObject
{
    public GlowTierSample(int tier, string label, BoxShadows shadow)
    {
        Tier = tier;
        Label = label;
        _shadow = shadow;
    }

    public int Tier { get; }

    public string Label { get; }

    [ObservableProperty]
    private BoxShadows _shadow;

    [ObservableProperty]
    private bool _isActive;
}

public sealed partial class DensitySample : ObservableObject
{
    public DensitySample(int preset, string label, Thickness rowPadding)
    {
        Preset = preset;
        Label = label;
        RowPadding = rowPadding;
    }

    public int Preset { get; }

    public string Label { get; }

    public Thickness RowPadding { get; }

    [ObservableProperty]
    private bool _isActive;
}
