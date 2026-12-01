using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Collections;

namespace Paperbunkr.App.ViewModels;

public sealed partial class CollectionMemberRowViewModel : ObservableObject
{
    private readonly Action<CollectionMemberRowViewModel> _onRemove;
    private readonly CollectionMember _member;
    private readonly Action<CollectionMemberRowViewModel>? _onUseAsCover;
    private LibraryTile? _tile;

    public CollectionMemberRowViewModel(CollectionMember member, Action<CollectionMemberRowViewModel> onRemove, Action<CollectionMemberRowViewModel>? onUseAsCover = null)
    {
        _member = member;
        CollectionItemId = member.CollectionItemId;
        DisplayTitle = member.DisplayTitle;
        KindLabel = member.Kind.ToString();
        Kind = member.Kind;
        _onRemove = onRemove;
        _onUseAsCover = onUseAsCover;
    }

    public CollectionMemberKind Kind { get; }

    public LibraryTile Tile => _tile ??= LibraryTile.FromMember(_member);

    [ObservableProperty]
    private bool _isDropTarget;

    public int? CollectionItemId { get; }

    public bool IsRuleMatched => CollectionItemId is null;

    public string? RuleMatchedTooltip => IsRuleMatched
        ? "Matches this collection's rule — edit the rule to exclude it."
        : null;

    public string DisplayTitle { get; }

    public string KindLabel { get; }

    public string KindLabelDisplay => IsRuleMatched ? $"{KindLabel} · matches rule" : KindLabel;

    [ObservableProperty]
    private bool _isCoverMember;

    public bool CanUseAsCover => !IsRuleMatched;

    public string UseAsCoverLabel => IsCoverMember ? "Stop using as the cover" : "Use as the cover";

    partial void OnIsCoverMemberChanged(bool value) => OnPropertyChanged(nameof(UseAsCoverLabel));

    [RelayCommand(CanExecute = nameof(CanUseAsCover))]
    private void UseAsCover() => _onUseAsCover?.Invoke(this);

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void Remove() => _onRemove(this);

    private bool CanRemove() => !IsRuleMatched;
}
