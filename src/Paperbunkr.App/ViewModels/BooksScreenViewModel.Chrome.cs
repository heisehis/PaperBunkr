using System;
using System.Globalization;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class BooksScreenViewModel
{
    public string HeaderSummary
    {
        get
        {
            int total = _allCards.Count(c => !c.IsGhost);
            int reading = _allCards.Count(c => c.Status == BookReadingStatus.Reading);
            string books = total == 1 ? "1 book" : string.Create(CultureInfo.CurrentCulture, $"{total:N0} books");
            return reading > 0 ? $"{books} · {reading} reading" : books;
        }
    }

    public string GroupButtonLabel => GroupField == BooksGroupField.None ? "Group" : $"Group: {GroupLabel}";

    public string SortButtonLabel =>
        SortField == BooksSortField.Title && SortDirection == SortDirection.Ascending ? "Sort" : $"Sort: {SortLabel}";

    public string SelectionOfLabel => string.Create(CultureInfo.CurrentCulture, $"of {_allCards.Count(c => !c.IsGhost):N0}");

    private void RaiseChromeLabels()
    {
        OnPropertyChanged(nameof(HeaderSummary));
        OnPropertyChanged(nameof(GroupButtonLabel));
        OnPropertyChanged(nameof(SortButtonLabel));
        OnPropertyChanged(nameof(SelectionOfLabel));
    }

    [RelayCommand]
    private void SetSelectionStatus(BookReadingStatus status)
    {
        var ids = Selection.SelectedIds.ToList();
        ActiveDropdown = null;
        if (ids.Count > 0 && new BookQuickEditService().SetStatus(ids, status))
        {
            Dispatcher.UIThread.Post(LoadFromDatabase);
        }
    }

    [RelayCommand]
    private void RateSelection(float? rating)
    {
        var ids = Selection.SelectedIds.ToList();
        ActiveDropdown = null;
        if (ids.Count > 0 && new BookQuickEditService().SetRating(ids, rating))
        {
            Dispatcher.UIThread.Post(LoadFromDatabase);
        }
    }

    public bool IsSelectionStatusOpen => ActiveDropdown == "selection-status";

    public bool IsSelectionRateOpen => ActiveDropdown == "selection-rate";

    [RelayCommand]
    private void ToggleSelectionStatus() => ActiveDropdown = ActiveDropdown == "selection-status" ? null : "selection-status";

    [RelayCommand]
    private void ToggleSelectionRate() => ActiveDropdown = ActiveDropdown == "selection-rate" ? null : "selection-rate";

    public Action? CommandBoxRequested { get; set; }

    [RelayCommand]
    private void OpenCommandBox() => CommandBoxRequested?.Invoke();

    [RelayCommand]
    private void ManageFolders()
    {
        ActiveDropdown = null;
        _goLibrarySettings();
    }
}
