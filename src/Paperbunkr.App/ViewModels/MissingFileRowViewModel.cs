using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public enum HealthSeverity
{
    Warning,
    Error,
}

public partial class MissingFileRowViewModel : ViewModelBase
{
    private readonly Func<MissingFileRowViewModel, Task> _onRelink;
    private readonly Action<MissingFileRowViewModel> _onDismiss;
    private readonly Action<MissingFileRowViewModel>? _onRestore;

    public MissingFileRowViewModel(
        int issueId,
        string displayLabel,
        Func<MissingFileRowViewModel, Task> onRelink,
        Action<MissingFileRowViewModel> onRemove,
        Action<MissingFileRowViewModel> onDismiss,
        HealthSeverity severity = HealthSeverity.Warning,
        string severityLabel = "Missing",
        Action<MissingFileRowViewModel>? onRestore = null)
    {
        IssueId = issueId;
        Severity = severity;
        SeverityLabel = severityLabel;
        DisplayLabel = displayLabel;
        _onRelink = onRelink;
        _onDismiss = onDismiss;
        _onRestore = onRestore;
        DeleteConfirm = new TwoStepConfirm(() => onRemove(this));
    }

    public int IssueId { get; }

    public string DisplayLabel { get; }

    public HealthSeverity Severity { get; }

    public string SeverityLabel { get; }

    public bool IsDismissed => _onRestore is not null;

    public bool IsError => !IsDismissed && Severity == HealthSeverity.Error;

    public bool IsWarning => !IsDismissed && Severity == HealthSeverity.Warning;

    public TwoStepConfirm DeleteConfirm { get; }

    public Paperbunkr.Data.Metadata.MissingFileMatch? Match { get; init; }

    public Action<MissingFileRowViewModel>? OnRelinkToMatch { get; init; }

    public bool HasMatch => Match is not null && OnRelinkToMatch is not null;

    public bool IsExactMatch => Match?.Tier == Paperbunkr.Data.Metadata.MissingFileMatchTier.Exact;

    public string? MatchLabel => Match is null
        ? null
        : IsExactMatch
            ? $"Likely match (same size and page count): {Match.CandidatePath}"
            : $"Possible match (same series, number and format): {Match.CandidatePath}";

    [RelayCommand]
    private void RelinkToMatch()
    {
        DeleteConfirm.Cancel();
        OnRelinkToMatch?.Invoke(this);
    }

    [RelayCommand]
    private async Task Relink()
    {
        DeleteConfirm.Cancel();
        await _onRelink(this);
    }

    [RelayCommand]
    private void Dismiss()
    {
        DeleteConfirm.Cancel();
        _onDismiss(this);
    }

    [RelayCommand]
    private void Restore()
    {
        DeleteConfirm.Cancel();
        _onRestore?.Invoke(this);
    }
}
