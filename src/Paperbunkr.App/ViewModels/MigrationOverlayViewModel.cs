using System;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class MigrationOverlayViewModel : ViewModelBase
{
    private readonly Action _onReviewInLibraryHealth;

    public MigrationOverlayViewModel(IFilePickerService filePicker, NeedsReviewViewModel needsReview, Action onReviewInLibraryHealth)
    {
        _onReviewInLibraryHealth = onReviewInLibraryHealth;
        Migration = new MigrationViewModel(filePicker, onCompleted: () => _ = needsReview.RefreshAsync());
    }

    public MigrationViewModel Migration { get; }

    public void Open() => Migration.ResetToLocate();

    [RelayCommand]
    private void ReviewInLibraryHealth() => _onReviewInLibraryHealth();

    [RelayCommand]
    private void SwitchToMigrate() => Migration.ResetToLocate();
}
