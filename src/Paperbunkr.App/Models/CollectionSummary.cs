using FluentIcons.Common;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Models;

public partial class CollectionSummary : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public int Id { get; init; }

    public required string Name { get; init; }

    public int Count { get; init; }

    public string? AccentColor { get; init; }

    public bool IsActive { get; init; }

    public bool IsSmart { get; init; }

    public string? IconGlyph { get; init; }

    public bool HasGlyph => Paperbunkr.App.Services.CollectionIconResolver.Resolve(IconGlyph) is not null;

    public bool ShowDot => !HasGlyph;

    public bool IsPinned { get; init; }

    public bool IsFirstUnpinned { get; init; }

    public double? ProgressFraction { get; init; }

    public bool HasProgress => ProgressFraction is not null;

    public double ProgressValue => ProgressFraction ?? 0;

    public string? ProgressText { get; init; }

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _isDropTarget;

    public TwoStepConfirm? DeleteConfirm { get; init; }
}
