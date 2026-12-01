using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class AdPageProposalRowViewModel : ViewModelBase
{
    private readonly Action<AdPageProposalRowViewModel> _onAccept;
    private readonly Action<AdPageProposalRowViewModel> _onReject;

    public AdPageProposalRowViewModel(
        int proposalId,
        int issueId,
        int pageNumber,
        string label,
        int distance,
        Action<AdPageProposalRowViewModel> onAccept,
        Action<AdPageProposalRowViewModel> onReject)
    {
        ProposalId = proposalId;
        IssueId = issueId;
        PageNumber = pageNumber;
        Label = label;
        Distance = distance;
        _onAccept = onAccept;
        _onReject = onReject;
    }

    public int ProposalId { get; }

    public int IssueId { get; }

    public int PageNumber { get; }

    public string Label { get; }

    public int Distance { get; }

    public string MatchLabel => Distance == 0 ? "Exact match" : $"{Distance} bit{(Distance == 1 ? string.Empty : "s")} off";

    [RelayCommand]
    private void Accept() => _onAccept(this);

    [RelayCommand]
    private void Reject() => _onReject(this);
}

public partial class AdPageGroupRowViewModel : ViewModelBase
{
    private readonly Action<AdPageGroupRowViewModel> _onAcceptAll;
    private readonly Action<AdPageGroupRowViewModel> _onRejectAll;

    public AdPageGroupRowViewModel(
        int? adHashId,
        string sourceLabel,
        IEnumerable<AdPageProposalRowViewModel> pages,
        Action<AdPageGroupRowViewModel> onAcceptAll,
        Action<AdPageGroupRowViewModel> onRejectAll)
    {
        AdHashId = adHashId;
        SourceLabel = sourceLabel;
        Pages = new ObservableCollection<AdPageProposalRowViewModel>(pages);
        _onAcceptAll = onAcceptAll;
        _onRejectAll = onRejectAll;
    }

    public int? AdHashId { get; }

    public string SourceLabel { get; }

    public ObservableCollection<AdPageProposalRowViewModel> Pages { get; }

    public int MatchCount => Pages.Count;

    public string CountLabel => MatchCount == 1 ? "1 page matches this ad" : $"{MatchCount} pages match this ad";

    public IReadOnlyList<int> ProposalIds => Pages.Select(p => p.ProposalId).ToList();

    [ObservableProperty]
    private Bitmap? _thumbnail;

    [ObservableProperty]
    private bool _isExpanded;

    [RelayCommand]
    private void AcceptAll() => _onAcceptAll(this);

    [RelayCommand]
    private void RejectAll() => _onRejectAll(this);

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}
