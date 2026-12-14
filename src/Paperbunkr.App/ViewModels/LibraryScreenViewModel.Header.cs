using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    public bool IsFiltersOpen => ActiveDropdown == "filters";

    public bool IsAddMenuOpen => ActiveDropdown == "addMenu";

    public bool IsMoreOpen => ActiveDropdown == "more";

    [RelayCommand]
    private void ToggleFilters()
    {
        if (ActiveDropdown == "filters")
        {
            ActiveDropdown = null;
            return;
        }

        TogglePublisherChipCommand.Execute(null);
        ActiveDropdown = "filters";
    }

    [RelayCommand]
    private void ToggleAddMenu() => ActiveDropdown = ActiveDropdown == "addMenu" ? null : "addMenu";

    [RelayCommand]
    private void ToggleMore() => ActiveDropdown = ActiveDropdown == "more" ? null : "more";

    private void CloseDropdownLater() => Dispatcher.UIThread.Post(() => ActiveDropdown = null);

    public int ActiveFilterCount =>
        (HasContentTypeFilter ? 1 : 0) + (HasPublisherFilter ? 1 : 0) + (FilterUnreadOnly ? 1 : 0)
        + (FilterMissingIssues ? 1 : 0) + (FilterTrackedOnly ? 1 : 0) + (SourceFilter is null ? 0 : 1);

    public bool HasActiveFilterCount => ActiveFilterCount > 0;

    internal void RaiseFilterCount()
    {
        OnPropertyChanged(nameof(ActiveFilterCount));
        OnPropertyChanged(nameof(HasActiveFilterCount));
    }

    [RelayCommand]
    private void ToggleCollectionChip(CollectionSummary? summary)
    {
        if (summary is null)
        {
            return;
        }

        bool active = summary.IsActive;
        Dispatcher.UIThread.Post(() =>
        {
            if (active)
            {
                SelectAllSeriesCommand.Execute(null);
            }
            else
            {
                SelectCollectionCommand.Execute(summary);
            }
        });
    }

    [ObservableProperty]
    private bool _isManagingCollections;

    [RelayCommand]
    private void OpenManageCollections()
    {
        CloseDropdownLater();
        IsManagingCollections = true;
    }

    [RelayCommand]
    private void CloseManageCollections()
    {
        IsManagingCollections = false;
        IsCreatingCollection = false;
    }

    [RelayCommand]
    private void CreateCollectionFromDialog()
    {
        if (string.IsNullOrWhiteSpace(NewCollectionName))
        {
            return;
        }

        using (var context = Services.PaperbunkrDb.CreateContext())
        {
            Paperbunkr.Data.Collections.CollectionService.Create(context, NewCollectionName.Trim());
        }

        NewCollectionName = string.Empty;
        LoadFromDatabase();
    }

    [RelayCommand]
    private void EditCollectionFromDialog(CollectionSummary? summary)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsManagingCollections = false;
            OpenCollectionPropertiesCommand.Execute(summary);
        });
    }

    [RelayCommand]
    private void GoalCollectionFromDialog(CollectionSummary? summary)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsManagingCollections = false;
            SetCollectionGoalCommand.Execute(summary);
        });
    }

    internal IFilePickerService? FilePicker { get; set; }

    internal Action? CommandBoxRequested { get; set; }

    [RelayCommand]
    private void OpenCommandBox()
    {
        CloseDropdownLater();
        CommandBoxRequested?.Invoke();
    }

    [RelayCommand]
    private void SurpriseMe()
    {
        CloseDropdownLater();
        var unread = Covers.Where(c => c.UnreadCount > 0).ToList();
        if (unread.Count == 0)
        {
            _showToast("Surprise me", "Nothing unread in this view.");
            return;
        }

        var pick = unread[Random.Shared.Next(unread.Count)];
        if (IsSeriesGranularity)
        {
            SpinTo(unread, pick);
            return;
        }

        _showToast("Tonight", pick.Name);
    }

    [RelayCommand]
    private async Task AddComicFolder()
    {
        CloseDropdownLater();
        if (FilePicker is null)
        {
            return;
        }

        string? folder = await FilePicker.PickFolderAsync("Add a folder of comics");
        if (!string.IsNullOrEmpty(folder))
        {
            await ImportPathsAsync(new[] { folder }, "Adding a folder");
        }
    }

    [RelayCommand]
    private async Task ImportComicFiles()
    {
        CloseDropdownLater();
        if (FilePicker is null)
        {
            return;
        }

        var files = await FilePicker.PickOpenFilesAsync("Import comics or reading lists", "*", "Comics and reading lists");
        if (files.Count > 0)
        {
            await ImportPathsAsync(files, "Importing files");
        }
    }

    [RelayCommand]
    private void AddPlaceholderIssue()
    {
        CloseDropdownLater();
        OpenAddIssueCommand.Execute(null);
    }
}
