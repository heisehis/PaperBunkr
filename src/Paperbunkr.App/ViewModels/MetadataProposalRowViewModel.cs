using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class MetadataProposalRowViewModel : ViewModelBase
{
    private readonly Action<MetadataProposalRowViewModel> _onAccept;
    private readonly Action<MetadataProposalRowViewModel> _onReject;

    public MetadataProposalRowViewModel(
        string issueLabel,
        string fieldLabel,
        string? currentValue,
        string? proposedValue,
        string sourceLabel,
        bool isAlreadyAccepted,
        Action<MetadataProposalRowViewModel> onAccept,
        Action<MetadataProposalRowViewModel> onReject)
    {
        IssueLabel = issueLabel;
        FieldLabel = fieldLabel;
        CurrentValue = string.IsNullOrEmpty(currentValue) ? "(empty)" : currentValue;
        ProposedValue = string.IsNullOrEmpty(proposedValue) ? "(empty)" : proposedValue;
        SourceLabel = sourceLabel;
        IsAlreadyAccepted = isAlreadyAccepted;
        _onAccept = onAccept;
        _onReject = onReject;
    }

    public string IssueLabel { get; }

    public string FieldLabel { get; }

    public string CurrentValue { get; }

    public string ProposedValue { get; }

    public string SourceLabel { get; }

    public bool IsAlreadyAccepted { get; }

    [ObservableProperty]
    private bool _isResolved;

    [ObservableProperty]
    private string? _resolutionLabel;

    [RelayCommand]
    private void Accept()
    {
        _onAccept(this);
        IsResolved = true;
        ResolutionLabel = "Accepted";
    }

    [RelayCommand]
    private void Reject()
    {
        _onReject(this);
        IsResolved = true;
        ResolutionLabel = "Rejected";
    }
}
