using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Scraper;

public sealed record ScrapePreviewResult(IReadOnlyCollection<int> Kept, IReadOnlyDictionary<int, IReadOnlySet<string>> ExcludedFields);

public sealed partial class ScrapePreviewFieldRow : ObservableObject
{
    private readonly Action _changed;

    public ScrapePreviewFieldRow(ScrapeFieldChange change, Action changed)
    {
        Change = change;
        _changed = changed;
        IsLocked = change.Field == ScrapeProposal.MovedToSeriesField;
    }

    public ScrapeFieldChange Change { get; }

    public string Field => Change.Field;

    public string Before => Change.Before;

    public string After => Change.After;

    public bool HadValue => Change.Before != "—";

    public bool IsLocked { get; }

    public bool CanToggle => !IsLocked;

    [ObservableProperty]
    private bool _isKept = true;

    partial void OnIsKeptChanged(bool value) => _changed();
}

public sealed partial class ScrapePreviewRow : ObservableObject
{
    private readonly Action _changed;

    public ScrapePreviewRow(ScrapeProposal proposal, Action? changed = null)
    {
        Proposal = proposal;
        _changed = changed ?? (() => { });
        Fields = proposal.Changes.Select(c => new ScrapePreviewFieldRow(c, OnFieldChanged)).ToList();
    }

    public ScrapeProposal Proposal { get; }

    public IReadOnlyList<ScrapePreviewFieldRow> Fields { get; }

    public string CoverKey => Proposal.IssueId.ToString();

    public string BookLabel => Proposal.BookLabel;

    public string MatchText => $"{ComicProviderFactory.DisplayName(Proposal.Provider)} · {Proposal.Volume.Name}{(Proposal.Volume.StartYear is { Length: > 0 } y ? $" ({y})" : "")}"
        + (Proposal.Details?.IssueNumber is { Length: > 0 } n ? $" #{n}" : " · series only");

    public int KeptFieldCount => Fields.Count(f => f.IsKept);

    public string ChangeCountText => Proposal.Changes.Count switch
    {
        0 => "no changes",
        1 => KeptFieldCount == 1 ? "1 change" : "0 of 1 change",
        int n when KeptFieldCount == n => $"{n} changes",
        int n => $"{KeptFieldCount} of {n} changes",
    };

    public bool IsSeriesOnly => Proposal.Details is null;

    public IReadOnlySet<string> ExcludedFields => Fields.Where(f => !f.IsKept).Select(f => f.Field).ToHashSet(StringComparer.Ordinal);

    [ObservableProperty]
    private bool _isKept = true;

    partial void OnIsKeptChanged(bool value) => _changed();

    private void OnFieldChanged()
    {
        OnPropertyChanged(nameof(KeptFieldCount));
        OnPropertyChanged(nameof(ChangeCountText));
        _changed();
    }

    [RelayCommand]
    private void KeepAllFields()
    {
        foreach (var field in Fields.Where(f => f.CanToggle))
        {
            field.IsKept = true;
        }
    }

    [RelayCommand]
    private void KeepNoFields()
    {
        foreach (var field in Fields.Where(f => f.CanToggle))
        {
            field.IsKept = false;
        }
    }
}

public sealed partial class ScrapePreviewDialogViewModel : ObservableObject
{
    private readonly Action<ScrapePreviewResult?> _resolve;

    public ScrapePreviewDialogViewModel(IReadOnlyList<ScrapeProposal> proposals, Action<IReadOnlyCollection<int>?> resolve)
        : this(proposals, result => resolve(result?.Kept))
    {
    }

    public ScrapePreviewDialogViewModel(IReadOnlyList<ScrapeProposal> proposals, Action<ScrapePreviewResult?> resolve)
    {
        _resolve = resolve;
        foreach (var proposal in proposals)
        {
            Rows.Add(new ScrapePreviewRow(proposal, OnSelectionChanged));
        }

        SelectedRow = Rows.FirstOrDefault();
    }

    public ObservableCollection<ScrapePreviewRow> Rows { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChanges), nameof(HasSelectedChanges), nameof(SelectedFields))]
    private ScrapePreviewRow? _selectedRow;

    public IReadOnlyList<ScrapeFieldChange> SelectedChanges => SelectedRow?.Proposal.Changes ?? Array.Empty<ScrapeFieldChange>();

    public IReadOnlyList<ScrapePreviewFieldRow> SelectedFields => SelectedRow?.Fields ?? Array.Empty<ScrapePreviewFieldRow>();

    public bool HasSelectedChanges => SelectedChanges.Count > 0;

    public string Subtitle
    {
        get
        {
            int seriesOnly = Rows.Count(r => r.IsSeriesOnly);
            int fields = Rows.Sum(r => r.Fields.Count);
            string comics = Rows.Count == 1 ? "1 comic" : $"{Rows.Count} comics";
            return $"{comics} · {fields} field{(fields == 1 ? "" : "s")} change · nothing is written until you apply"
                + (seriesOnly > 0 ? $" · {seriesOnly} matched the series only" : string.Empty);
        }
    }

    public int SelectedFieldCount => Rows.Where(r => r.IsKept).Sum(r => r.KeptFieldCount);

    public string SelectionText
    {
        get
        {
            int comics = Rows.Count(r => r.IsKept);
            return $"{(comics == 1 ? "1 comic" : $"{comics} comics")} · {(SelectedFieldCount == 1 ? "1 field" : $"{SelectedFieldCount} fields")} selected";
        }
    }

    public string ApplyLabel => SelectedFieldCount == 1 ? "Apply 1 change" : $"Apply {SelectedFieldCount} changes";

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedFieldCount));
        OnPropertyChanged(nameof(SelectionText));
        OnPropertyChanged(nameof(ApplyLabel));
        ApplyCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void KeepAll()
    {
        foreach (var row in Rows)
        {
            row.IsKept = true;
        }
    }

    [RelayCommand]
    private void KeepNone()
    {
        foreach (var row in Rows)
        {
            row.IsKept = false;
        }
    }

    [RelayCommand]
    private void DropSeriesOnly()
    {
        foreach (var row in Rows.Where(r => r.IsSeriesOnly))
        {
            row.IsKept = false;
        }
    }

    [RelayCommand]
    private void ToggleSelected()
    {
        if (SelectedRow is not null)
        {
            SelectedRow.IsKept = !SelectedRow.IsKept;
        }
    }

    private bool CanApply() => Rows.Any(r => r.IsKept && (r.KeptFieldCount > 0 || r.Fields.Count == 0));

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        var kept = Rows.Where(r => r.IsKept && (r.KeptFieldCount > 0 || r.Fields.Count == 0)).ToList();
        var excluded = kept.Where(r => r.ExcludedFields.Count > 0).ToDictionary(r => r.Proposal.IssueId, r => r.ExcludedFields);
        _resolve(new ScrapePreviewResult(kept.Select(r => r.Proposal.IssueId).ToList(), excluded));
    }

    [RelayCommand]
    private void ApplyNothing() => _resolve(new ScrapePreviewResult(Array.Empty<int>(), new Dictionary<int, IReadOnlySet<string>>()));
}
