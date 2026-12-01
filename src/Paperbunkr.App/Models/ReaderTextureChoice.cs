using System;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Models;

public sealed partial class ReaderTextureChoice : ObservableObject
{
    public ReaderTextureChoice(string id, string displayName, Action<string> select)
    {
        Id = id;
        DisplayName = displayName;
        SelectCommand = new RelayCommand(() => select(id));
    }

    public string Id { get; }
    public string DisplayName { get; }
    public string AutomationName => DisplayName + " texture";
    public ICommand SelectCommand { get; }

    [ObservableProperty]
    private bool _isActive;
}
