using System;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public sealed record ContinuityUniverseAutoLinkInfo(
    int Id,
    int ContinuityId,
    string MetronUniverseId,
    string MetronUniverseName,
    string VerseDbUniverseId,
    string VerseDbUniverseName,
    int IssueCount,
    bool NeedsReview);

public partial class ContinuityUniverseAutoLinkRowViewModel : ViewModelBase
{
    private readonly Action<ContinuityUniverseAutoLinkRowViewModel> _undo;
    private readonly Action<ContinuityUniverseAutoLinkRowViewModel> _open;

    public ContinuityUniverseAutoLinkRowViewModel(
        ContinuityUniverseAutoLinkInfo info,
        Action<ContinuityUniverseAutoLinkRowViewModel> undo,
        Action<ContinuityUniverseAutoLinkRowViewModel> open)
    {
        Info = info;
        _undo = undo;
        _open = open;
    }

    public ContinuityUniverseAutoLinkInfo Info { get; }

    public string MetronUniverseLabel => $"{Info.MetronUniverseName} · Metron #{Info.MetronUniverseId}";

    public string VerseDbUniverseLabel => $"{Info.VerseDbUniverseName} · VerseDB #{Info.VerseDbUniverseId}";

    public bool NeedsReview => Info.NeedsReview;

    public string Summary => Info.NeedsReview
        ? $"Needs review: only {Info.IssueCount} matched issue{(Info.IssueCount == 1 ? string.Empty : "s")} still back this link"
        : $"Linked automatically from {Info.IssueCount} matched issues";

    [RelayCommand]
    private void Undo() => _undo(this);

    [RelayCommand]
    private void Open() => _open(this);
}
