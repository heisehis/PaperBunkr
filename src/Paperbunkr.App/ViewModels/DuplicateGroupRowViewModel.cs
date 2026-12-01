using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class DuplicateGroupRowViewModel : ViewModelBase
{
    private readonly Action<DuplicateGroupRowViewModel> _onResolve;
    private readonly Action<DuplicateGroupRowViewModel> _onDismiss;
    private readonly Action<DuplicateGroupRowViewModel>? _onResolveKeepFiles;
    private readonly Action<DuplicateGroupRowViewModel>? _onCompare;

    public DuplicateGroupRowViewModel(
        string groupLabel,
        IReadOnlyList<Issue> members,
        Action<DuplicateGroupRowViewModel> onResolve,
        Action<DuplicateGroupRowViewModel> onDismiss,
        Action<DuplicateGroupRowViewModel>? onResolveKeepFiles = null,
        Action<DuplicateGroupRowViewModel>? onCompare = null)
    {
        _onCompare = onCompare;
        GroupLabel = groupLabel;
        _onResolve = onResolve;
        _onDismiss = onDismiss;
        _onResolveKeepFiles = onResolveKeepFiles;

        string groupKey = Guid.NewGuid().ToString();
        var keeper = Paperbunkr.Data.Metadata.DuplicateKeeperRanker.Recommend(members);
        Candidates = new ObservableCollection<DuplicateCandidateViewModel>(
            members.Select(i => new DuplicateCandidateViewModel(i, groupKey)
            {
                IsRecommended = keeper?.IssueId == i.Id,
                RecommendedReason = keeper?.IssueId == i.Id ? keeper.Reason : null,
            }));
        Candidates[0].IsKeep = true;

        IssueIds = members.Select(i => i.Id).ToList();
    }

    public string GroupLabel { get; }

    public ObservableCollection<DuplicateCandidateViewModel> Candidates { get; }

    public IReadOnlyList<int> IssueIds { get; }

    public IReadOnlyList<int> NonKeptIssueIds => Candidates.Where(c => !c.IsKeep).Select(c => c.IssueId).ToList();

    [RelayCommand]
    private void Resolve() => _onResolve(this);

    [RelayCommand]
    private void ResolveKeepFiles() => _onResolveKeepFiles?.Invoke(this);

    public bool CanResolveKeepFiles => _onResolveKeepFiles is not null;

    [RelayCommand]
    private void Compare() => _onCompare?.Invoke(this);

    public bool CanCompare => _onCompare is not null;

    [RelayCommand]
    private void Dismiss() => _onDismiss(this);
}
