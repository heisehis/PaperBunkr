using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.ViewModels;

/// <summary>First-launch setup shown until the user has added a comic at least once.</summary>
public sealed partial class WelcomeViewModel : ObservableObject
{
    private readonly IPlatformStorage storage;
    private readonly LibraryService library;
    private readonly LibraryViewModel libraryViewModel;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? statusMessage;

    public WelcomeViewModel(IPlatformStorage storage, LibraryService library, LibraryViewModel libraryViewModel)
    {
        this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
        this.library = library ?? throw new ArgumentNullException(nameof(library));
        this.libraryViewModel = libraryViewModel ?? throw new ArgumentNullException(nameof(libraryViewModel));
    }

    public INavigationService? Navigation { get; set; }

    [RelayCommand]
    private async Task PickSingleFileAsync()
    {
        if (IsBusy)
            return;
        IsBusy = true;
        StatusMessage = null;
        try
        {
            var picked = await storage.PickComicAsync();
            if (picked is null)
                return;
            var result = await library.AddAsync(picked);
            if (result.Entry is not null)
            {
                libraryViewModel.RefreshFromService();
                Navigation?.ReplaceTabRoot(MobileTab.Library, libraryViewModel);
                return;
            }
            StatusMessage = result.Message ?? (result.Error.HasValue
                ? "That file is not a readable comic."
                : "That file could not be added.");
        }
        catch (Exception ex)
        {
            StatusMessage = "Couldn't add that file. " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
