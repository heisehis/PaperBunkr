using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ProposalGroupViewModel : ViewModelBase
{
    public const int RowLimit = 500;

    private readonly Func<ProposalGroupViewModel, IReadOnlyList<MetadataProposalRowViewModel>> _loadRows;
    private readonly Action<ProposalGroupViewModel> _onAcceptAll;
    private readonly Action<ProposalGroupViewModel> _onRejectAll;
    private bool _rowsLoaded;

    public ProposalGroupViewModel(
        MetadataProposalStatus status,
        MetadataProposalField field,
        MetadataProposalSource source,
        ExternalMetadataProvider? provider,
        int count,
        Func<ProposalGroupViewModel, IReadOnlyList<MetadataProposalRowViewModel>> loadRows,
        Action<ProposalGroupViewModel> onAcceptAll,
        Action<ProposalGroupViewModel> onRejectAll)
    {
        Status = status;
        Field = field;
        Source = source;
        Provider = provider;
        _count = count;
        _loadRows = loadRows;
        _onAcceptAll = onAcceptAll;
        _onRejectAll = onRejectAll;
        Rows = new ObservableCollection<MetadataProposalRowViewModel>();
        RejectAllConfirm = new TwoStepConfirm(() => _onRejectAll(this), "Reject All", "Confirm reject all?");
        AcceptAllConfirm = new TwoStepConfirm(() => _onAcceptAll(this), "Accept All", "Confirm accept all?");
    }

    public MetadataProposalStatus Status { get; }

    public bool IsPending => Status == MetadataProposalStatus.Pending;

    public MetadataProposalField Field { get; }

    public MetadataProposalSource Source { get; }

    public ExternalMetadataProvider? Provider { get; }

    public string Title => Provider is { } provider
        ? $"{Field} · {Source} ({provider})"
        : Field == MetadataProposalField.Genre && Source == Paperbunkr.Data.Metadata.SynopsisGenreInferrer.Source
            ? $"{Field} · Read from the synopsis"
            : $"{Field} · {Source}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountLabel), nameof(HiddenRowsLabel), nameof(HasHiddenRows))]
    private int _count;

    public string CountLabel => Count == 1 ? "1 proposal" : $"{Count:N0} proposals";

    public ObservableCollection<MetadataProposalRowViewModel> Rows { get; }

    public bool HasHiddenRows => IsExpanded && Count > Rows.Count;

    public string HiddenRowsLabel => $"Showing the latest {Rows.Count:N0} of {Count:N0}. Accept All / Reject All cover the whole group.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHiddenRows))]
    private bool _isExpanded;

    public TwoStepConfirm RejectAllConfirm { get; }

    public TwoStepConfirm AcceptAllConfirm { get; }

    [RelayCommand]
    private void ToggleExpanded()
    {
        IsExpanded = !IsExpanded;
        if (IsExpanded && !_rowsLoaded)
        {
            _rowsLoaded = true;
            foreach (var row in _loadRows(this))
            {
                Rows.Add(row);
            }

            OnPropertyChanged(nameof(HasHiddenRows));
            OnPropertyChanged(nameof(HiddenRowsLabel));
        }
    }

    [RelayCommand]
    private void AcceptAll() => _onAcceptAll(this);

    public void NotifyRowResolved() => Count = Math.Max(0, Count - 1);
}
