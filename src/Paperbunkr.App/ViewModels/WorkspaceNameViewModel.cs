using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public partial class WorkspaceNameViewModel : ViewModelBase
{
    private readonly Action _onCancel;
    private Action<string>? _onConfirm;

    public WorkspaceNameViewModel(Action onCancel)
    {
        _onCancel = onCancel;
    }

    public void Begin(string? initial, Action<string> onConfirm, string heading = WorkspaceHeading, string hint = WorkspaceHint)
    {
        Name = initial ?? string.Empty;
        _onConfirm = onConfirm;
        Heading = heading;
        Hint = hint;
    }

    public const string WorkspaceHeading = "NAME THIS WORKSPACE";
    public const string WorkspaceHint = "Reusing an existing name overwrites that workspace.";

    [ObservableProperty]
    private string _heading = WorkspaceHeading;

    [ObservableProperty]
    private string _hint = WorkspaceHint;

    [ObservableProperty]
    private string _name = string.Empty;

    partial void OnNameChanged(string value) => SaveCommand.NotifyCanExecuteChanged();

    private bool CanSave() => !string.IsNullOrWhiteSpace(Name);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() => _onConfirm?.Invoke(Name.Trim());

    [RelayCommand]
    private void Cancel() => _onCancel();
}
