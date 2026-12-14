using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class StoryEventCandidateRowViewModel : ViewModelBase
{
    private readonly Func<StoryEventCandidateRowViewModel, Task> _onAccept;
    private readonly Action<StoryEventCandidateRowViewModel> _onDismiss;
    private readonly Action? _onStateChanged;

    public StoryEventCandidateRowViewModel(StoryEventCandidate candidate, Func<StoryEventCandidateRowViewModel, Task> onAccept, Action<StoryEventCandidateRowViewModel> onDismiss, Action? onStateChanged = null)
    {
        Candidate = candidate;
        _onAccept = onAccept;
        _onDismiss = onDismiss;
        _onStateChanged = onStateChanged;
    }

    public StoryEventCandidate Candidate { get; }

    public string ArcName => Candidate.ArcName;

    public string Publisher => Candidate.Publisher;

    public string Reason => Candidate.Reason;

    public bool IsStrong => Candidate.Strength == FormatSignalStrength.Strong;

    public int MemberCount => Candidate.Members.Count;

    public IReadOnlyList<string> CoverKeys => Candidate.Members.Take(12)
        .Select(m => Services.CoverFingerprint.Stem(m.Issue.Id, m.Issue.FilePath, m.Issue.FileSize))
        .ToList();

    public string MoreLabel => MemberCount > 12 ? $"+{MemberCount - 12}" : string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    [NotifyCanExecuteChangedFor(nameof(DismissCommand))]
    private bool _isAccepting;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string? _batchError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    [NotifyCanExecuteChangedFor(nameof(DismissCommand))]
    private bool _isQueueBusy;

    public bool CanAct => !IsAccepting && !IsQueueBusy;

    partial void OnIsSelectedChanged(bool value) => _onStateChanged?.Invoke();
    partial void OnIsAcceptingChanged(bool value) => _onStateChanged?.Invoke();

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task Accept()
    {
        IsAccepting = true;
        try
        {
            await _onAccept(this);
        }
        finally
        {
            IsAccepting = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void Dismiss() => _onDismiss(this);
}
