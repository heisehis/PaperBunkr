using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class SeriesBulkFieldViewModel : ObservableObject
{
    public SeriesBulkFieldDescriptor Descriptor { get; }

    public SeriesBulkFieldViewModel(SeriesBulkFieldDescriptor descriptor)
    {
        Descriptor = descriptor;
    }

    public string Label => Descriptor.Label;
    public string? Caveat => Descriptor.Caveat;
    public bool HasCaveat => Descriptor.Caveat is not null;
    public bool IsTextKind => Descriptor.Kind == FieldKind.Text;
    public bool IsEnumKind => Descriptor.Kind == FieldKind.Enum;

    public IReadOnlyList<string> Options => Descriptor.Options ?? [];

    [ObservableProperty]
    private string _value = string.Empty;

    [ObservableProperty]
    private bool _isStaged;

    partial void OnValueChanged(string value) => IsStaged = true;

    [RelayCommand] private void SetValue(string value) => Value = value;
}
