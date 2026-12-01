using System;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class RemovedLibraryEntryRowViewModel : ViewModelBase
{
    private readonly Action<RemovedLibraryEntryRowViewModel> _onRestore;

    public RemovedLibraryEntryRowViewModel(
        int entryId,
        string displayLabel,
        string? filePath,
        DateTime removedAtUtc,
        Action<RemovedLibraryEntryRowViewModel> onRestore)
    {
        EntryId = entryId;
        DisplayLabel = displayLabel;
        FilePath = filePath;
        RemovedAtUtc = removedAtUtc;
        _onRestore = onRestore;
    }

    public int EntryId { get; }

    public string DisplayLabel { get; }

    public string? FilePath { get; }

    public DateTime RemovedAtUtc { get; }

    public string RemovedWhenLabel => RemovedAtUtc.ToLocalTime().ToString("MMM d, yyyy h:mm tt");

    [RelayCommand]
    private void Restore() => _onRestore(this);
}
