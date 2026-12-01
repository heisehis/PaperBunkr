using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed partial class GlyphChoice : ObservableObject
{
    public GlyphChoice(string name, string label, string automationName, bool isSuggested = false)
    {
        Name = name;
        Label = label;
        AutomationName = automationName;
        IsSuggested = isSuggested;
    }

    public GlyphChoice(CollectionGlyphOption option)
        : this(option.Name, option.Label, $"{option.Label} icon")
    {
    }

    public static GlyphChoice ForHero(HeroGlyph hero) =>
        new(new CollectionIcon(CollectionIconKind.Hero, hero.Slug).ToStored(), hero.Label, $"{hero.Label} icon");

    public static GlyphChoice ForPublisher(string publisher, bool isSuggested) =>
        new(new CollectionIcon(CollectionIconKind.Publisher, publisher).ToStored(), isSuggested ? $"{publisher} (suggested)" : publisher, $"{publisher} logo", isSuggested);

    public static GlyphChoice ForFile(string fileName, string label) =>
        new(new CollectionIcon(CollectionIconKind.File, fileName).ToStored(), label, $"{label} image");

    public string Name { get; }

    public string Label { get; }

    public string AutomationName { get; }

    public bool IsSuggested { get; }

    [ObservableProperty]
    private bool _isSelected;
}

public sealed partial class CoverStyleChoice : ObservableObject
{
    public CoverStyleChoice(CollectionCoverStyle style, string label, string description)
    {
        Style = style;
        Label = label;
        Description = description;
    }

    public CollectionCoverStyle Style { get; }

    public string Label { get; }

    public string Description { get; }

    [ObservableProperty]
    private bool _isSelected;
}
