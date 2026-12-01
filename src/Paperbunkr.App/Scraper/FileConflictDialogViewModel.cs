using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Organizing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed partial class FileConflictDialogViewModel : ObservableObject
{
    private readonly Action<(CollisionResolution Resolution, bool ApplyToAllRemaining)> _resolve;

    public string IncomingBookLabel { get; }
    public string ExistingBookLabel { get; }
    public string DestinationPath { get; }

    [ObservableProperty]
    private bool _applyToAllRemaining;

    public FileConflictDialogViewModel(string incomingBookLabel, string existingBookLabel, string destinationPath,
        Action<(CollisionResolution Resolution, bool ApplyToAllRemaining)> resolve)
    {
        IncomingBookLabel = incomingBookLabel;
        ExistingBookLabel = existingBookLabel;
        DestinationPath = destinationPath;
        _resolve = resolve;
    }

    [RelayCommand]
    private void Replace() => _resolve((CollisionResolution.Replace, ApplyToAllRemaining));

    [RelayCommand]
    private void Rename() => _resolve((CollisionResolution.Rename, ApplyToAllRemaining));

    [RelayCommand]
    private void Skip() => _resolve((CollisionResolution.Skip, ApplyToAllRemaining));
}
