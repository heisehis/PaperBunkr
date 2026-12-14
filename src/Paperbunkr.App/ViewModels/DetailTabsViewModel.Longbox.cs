using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class DetailTabsViewModel
{
    private bool _isPicking;
    private int? _nextUpIssueId;

    public DetailBandViewModel? Band { get; set; }

    public bool ShowSelectionBar => SelectedIssueIds.Count > 1 || (_isPicking && SelectedIssueIds.Count > 0);

    public string SelectionLabel => $"{SelectedIssueIds.Count:N0} selected";

    public bool CanQuickRateSelection => SelectedIssueIds.Count == 1;

    public string GroupButtonLabel => $"Group: {CreateDetailListOptions(() => { }).GroupBy}";

    public string SortButtonLabel
    {
        get
        {
            var options = CreateDetailListOptions(() => { });
            return $"Sort: {options.SortBy}{(options.SortDescending ? " ↓" : " ↑")}";
        }
    }

    public double PosterScale => _detailLayoutState.PosterScale;

    public bool IsPosterSmall => PosterScale < 0.9;

    public bool IsPosterMedium => PosterScale is >= 0.9 and <= 1.1;

    public bool IsPosterLarge => PosterScale > 1.1;

    public IssueCardSample? FirstSelectedCard => Issues.Concat(Specials).FirstOrDefault(c => c.IsSelected);

    public IReadOnlyList<ContextMenuEntry>? MenuFor(IssueCardSample issue) => new DetailIssueContextMenuBuilder(this).Build(issue);

    public IReadOnlyList<ContextMenuEntry> GroupMenu()
    {
        var options = CreateDetailListOptions(() => { });
        return options.GroupChoices.Select(name => ContextMenuEntry.Item(name, new RelayCommand(() =>
        {
            options.GroupBy = name;
            options.ApplyCommand.Execute(null);
        }), isChecked: name == options.GroupBy)).ToList();
    }

    public IReadOnlyList<ContextMenuEntry> SortMenu()
    {
        var options = CreateDetailListOptions(() => { });
        var entries = options.SortChoices.Select(name => ContextMenuEntry.Item(name, new RelayCommand(() =>
        {
            options.SortBy = name;
            options.ApplyCommand.Execute(null);
        }), isChecked: name == options.SortBy)).ToList();
        entries.Add(ContextMenuEntry.Separator);
        entries.Add(ContextMenuEntry.Item("Descending", new RelayCommand(() =>
        {
            options.SortDescending = !options.SortDescending;
            options.ApplyCommand.Execute(null);
        }), isChecked: options.SortDescending));
        return entries;
    }

    public void SetNextUp(int? issueId)
    {
        _nextUpIssueId = issueId;
        ApplyNextUp();
    }

    private void ApplyNextUp()
    {
        foreach (var card in Issues.Concat(Specials))
        {
            card.IsNextUp = card.Id == _nextUpIssueId;
        }
    }

    [RelayCommand]
    private void SetPosterScale(string? scale)
    {
        double value = scale switch
        {
            "small" => 0.75,
            "large" => 1.3,
            _ => 1.0,
        };
        if (value == _detailLayoutState.PosterScale)
        {
            return;
        }

        _detailLayoutState = _detailLayoutState with { PosterScale = value };
        RenderIssueLayout();
        ListLayouts?.TrackChange();
    }

    [RelayCommand]
    private void ClearSelection()
    {
        _selection.Clear(Issues.Concat(Specials));
        _isPicking = false;
        _onSelectionChanged?.Invoke();
        RaiseSelectionState();
    }

    public void SetSelectedReadState(bool read)
    {
        if (FirstSelectedCard is not { } card)
        {
            return;
        }

        if (read)
        {
            MarkIssueReadCommand.Execute(card);
        }
        else
        {
            MarkIssueUnreadCommand.Execute(card);
        }
    }

    private void RaiseSelectionState()
    {
        OnPropertyChanged(nameof(ShowSelectionBar));
        OnPropertyChanged(nameof(SelectionLabel));
        OnPropertyChanged(nameof(CanQuickRateSelection));
    }

    private void RaiseLayoutLabels()
    {
        OnPropertyChanged(nameof(GroupButtonLabel));
        OnPropertyChanged(nameof(SortButtonLabel));
        OnPropertyChanged(nameof(PosterScale));
        OnPropertyChanged(nameof(IsPosterSmall));
        OnPropertyChanged(nameof(IsPosterMedium));
        OnPropertyChanged(nameof(IsPosterLarge));
    }
}
