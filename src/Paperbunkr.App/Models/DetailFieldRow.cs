using System;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Models;

public partial class DetailFieldRow : ObservableObject
{
    public DetailFieldRow(string label, string value, bool isLink)
    {
        Label = label;
        Value = value;
        IsLink = isLink;
    }

    public string Label { get; }

    public string Value { get; }

    public bool IsLink { get; }

    [RelayCommand]
    private void OpenLink()
    {
        if (!IsLink)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = Value, UseShellExecute = true });
        }
        catch
        {
        }
    }
}
