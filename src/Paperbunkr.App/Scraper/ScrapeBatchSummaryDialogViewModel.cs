using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Scraper;

public enum ScrapeSummaryChoiceKind
{
    Done,
    Undo,
    Review,
}

public sealed record ScrapeSummaryChoice(ScrapeSummaryChoiceKind Kind, IReadOnlyList<int> IssueIds)
{
    public static readonly ScrapeSummaryChoice Done = new(ScrapeSummaryChoiceKind.Done, Array.Empty<int>());

    public static readonly ScrapeSummaryChoice Undo = new(ScrapeSummaryChoiceKind.Undo, Array.Empty<int>());

    public static ScrapeSummaryChoice Review(IReadOnlyList<int> issueIds) => new(ScrapeSummaryChoiceKind.Review, issueIds);
}

public sealed class ScrapeSummaryRow(ScrapeBookOutcome outcome)
{
    public ScrapeBookOutcome Outcome { get; } = outcome;

    public string BookLabel => Outcome.BookLabel;

    public string? Reason => Outcome.Reason;

    public bool HasReason => !string.IsNullOrWhiteSpace(Outcome.Reason);

    public string ActionLabel => Outcome.Kind switch
    {
        ScrapeOutcomeKind.Failed => "Try again",
        ScrapeOutcomeKind.NoMatchFound => "Search again",
        _ => "Review",
    };
}

public sealed partial class ScrapeBatchSummaryDialogViewModel : ObservableObject
{
    private readonly Action<ScrapeSummaryChoice> _resolve;

    public int Applied { get; }
    public int SkippedByUser { get; }
    public int NoMatchFound { get; }
    public int Failed { get; }
    public int Total { get; }

    public ObservableCollection<ScrapeBookOutcome> AppliedOutcomes { get; }
    public ObservableCollection<ScrapeBookOutcome> SkippedOutcomes { get; }
    public ObservableCollection<ScrapeBookOutcome> NoMatchOutcomes { get; }
    public ObservableCollection<ScrapeBookOutcome> FailedOutcomes { get; }

    public IReadOnlyList<ScrapeSummaryRow> NeedsYouRows { get; }
    public IReadOnlyList<ScrapeSummaryRow> SkippedRows { get; }
    public IReadOnlyList<ScrapeSummaryRow> AppliedRows { get; }

    public bool HasApplied => AppliedOutcomes.Count > 0;
    public bool HasSkipped => SkippedOutcomes.Count > 0;
    public bool HasNoMatch => NoMatchOutcomes.Count > 0;
    public bool HasFailed => FailedOutcomes.Count > 0;
    public bool HasNeedsYou => NeedsYouRows.Count > 0;

    public bool CanUndo { get; }

    public string Subtitle { get; }

    public string NeedsYouHeader => $"Needs you · {NeedsYouRows.Count}";

    public string SkippedHeader => $"Skipped · {SkippedRows.Count}";

    public string AppliedHeader => $"Applied · {AppliedRows.Count}";

    public string ReviewAllLabel => NeedsYouRows.Count == 1 ? "Review it" : $"Review all {NeedsYouRows.Count}";

    [ObservableProperty]
    private bool _isSkippedOpen;

    [ObservableProperty]
    private bool _isAppliedOpen;

    public ScrapeBatchSummaryDialogViewModel(ScrapeBatchResult result, Action resolve)
        : this(result, _ => resolve())
    {
    }

    public ScrapeBatchSummaryDialogViewModel(ScrapeBatchResult result, Action<ScrapeSummaryChoice> resolve, TimeSpan? duration = null, bool canUndo = false)
    {
        _resolve = resolve;
        Applied = result.Applied;
        SkippedByUser = result.SkippedByUser;
        NoMatchFound = result.NoMatchFound;
        Failed = result.Failed;
        Total = result.Total;
        CanUndo = canUndo && result.Applied > 0;

        AppliedOutcomes = new ObservableCollection<ScrapeBookOutcome>(result.Outcomes.Where(o => o.Kind == ScrapeOutcomeKind.Applied));
        SkippedOutcomes = new ObservableCollection<ScrapeBookOutcome>(result.Outcomes.Where(o => o.Kind == ScrapeOutcomeKind.SkippedByUser));
        NoMatchOutcomes = new ObservableCollection<ScrapeBookOutcome>(result.Outcomes.Where(o => o.Kind == ScrapeOutcomeKind.NoMatchFound));
        FailedOutcomes = new ObservableCollection<ScrapeBookOutcome>(result.Outcomes.Where(o => o.Kind == ScrapeOutcomeKind.Failed));

        NeedsYouRows = FailedOutcomes.Concat(NoMatchOutcomes).Select(o => new ScrapeSummaryRow(o)).ToList();
        SkippedRows = SkippedOutcomes.Select(o => new ScrapeSummaryRow(o)).ToList();
        AppliedRows = AppliedOutcomes.Select(o => new ScrapeSummaryRow(o)).ToList();

        string comics = Total == 1 ? "1 comic" : $"{Total} comics";
        Subtitle = duration is TimeSpan took ? $"{comics} · {Took(took)}" : comics;
    }

    private static string Took(TimeSpan took) => took.TotalMinutes >= 1
        ? $"{(int)took.TotalMinutes} min {took.Seconds} s"
        : $"{Math.Max(1, (int)Math.Round(took.TotalSeconds))} s";

    [RelayCommand]
    private void ToggleSkipped() => IsSkippedOpen = !IsSkippedOpen;

    [RelayCommand]
    private void ToggleApplied() => IsAppliedOpen = !IsAppliedOpen;

    [RelayCommand]
    private void ReviewOne(ScrapeSummaryRow? row)
    {
        if (row is not null)
        {
            _resolve(ScrapeSummaryChoice.Review(new[] { row.Outcome.IssueId }));
        }
    }

    [RelayCommand]
    private void ReviewAll() => _resolve(ScrapeSummaryChoice.Review(NeedsYouRows.Select(r => r.Outcome.IssueId).ToList()));

    [RelayCommand]
    private void UndoRun()
    {
        if (CanUndo)
        {
            _resolve(ScrapeSummaryChoice.Undo);
        }
    }

    [RelayCommand]
    private void Ok() => _resolve(ScrapeSummaryChoice.Done);
}
