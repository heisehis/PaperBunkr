using System;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class ContinuityUniverseLinkSuggestionRowViewModel : ViewModelBase
{
    private readonly Action<ContinuityUniverseLinkSuggestionRowViewModel> _accept;
    private readonly Action<ContinuityUniverseLinkSuggestionRowViewModel> _dismiss;

    public ContinuityUniverseLinkSuggestionRowViewModel(
        ContinuityUniverseLinkSuggestion suggestion,
        Action<ContinuityUniverseLinkSuggestionRowViewModel> accept,
        Action<ContinuityUniverseLinkSuggestionRowViewModel> dismiss)
    {
        Suggestion = suggestion;
        _accept = accept;
        _dismiss = dismiss;
    }

    public ContinuityUniverseLinkSuggestion Suggestion { get; }

    public string MetronUniverseLabel => $"{Suggestion.MetronUniverseName} · Metron #{Suggestion.MetronUniverseId}";

    public string VerseDbUniverseLabel => $"{Suggestion.VerseDbUniverseName} · VerseDB #{Suggestion.VerseDbUniverseId}";

    public string EvidenceSummary => $"{Suggestion.IssueCount} matched issues across {Suggestion.Series.Count} series";

    public string SupportingIssues => string.Join(" · ", Suggestion.Issues.Take(6).Select(FormatIssue));

    private static string FormatIssue(ContinuityUniverseIssueSupport issue)
    {
        string providerIds = string.Join(" / ", new[]
        {
            issue.MetronIssueId is null ? null : $"Metron issue #{issue.MetronIssueId}",
            issue.VerseDbIssueId is null ? null : $"VerseDB issue #{issue.VerseDbIssueId}",
        }.Where(value => value is not null));
        string arcs = issue.VerseDbStoryArcs.Count == 0
            ? string.Empty
            : $" · VerseDB arcs: {string.Join(", ", issue.VerseDbStoryArcs.Select(arc => $"{arc.Name} (#{arc.ExternalId})"))}";
        return string.IsNullOrEmpty(providerIds)
            ? $"{issue.IssueLabel}{arcs}"
            : $"{issue.IssueLabel} [{providerIds}]{arcs}";
    }

    public string AdditionalEvidence => Suggestion.Issues.Count > 6 ? $"and {Suggestion.Issues.Count - 6} more" : string.Empty;

    [RelayCommand]
    private void Accept() => _accept(this);

    [RelayCommand]
    private void Dismiss() => _dismiss(this);
}
