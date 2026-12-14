using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public sealed class SmartMenuItem
{
    public SmartMenuItem(string label, Action run, string note = "", bool isChecked = false)
    {
        Label = label;
        Note = note;
        IsChecked = isChecked;
        Run = run;
    }

    public string Label { get; }

    public string Note { get; }

    public bool IsChecked { get; }

    internal Action Run { get; }
}

public partial class SmartMenu : ObservableObject
{
    private readonly List<SmartMenuItem> _all;
    private readonly Action<string>? _commit;

    public SmartMenu(IEnumerable<SmartMenuItem> items, string? watermark = null, Action<string>? commit = null)
    {
        _all = items.ToList();
        _commit = commit;
        Watermark = watermark;
        Items = new ObservableCollection<SmartMenuItem>(_all);
    }

    public string? Watermark { get; }

    public bool HasBox => Watermark is not null;

    public bool AllowsFreeValue => _commit is not null;

    public ObservableCollection<SmartMenuItem> Items { get; }

    public event Action? CloseRequested;

    [ObservableProperty]
    private string _query = string.Empty;

    partial void OnQueryChanged(string value)
    {
        Items.Clear();
        foreach (var item in _all.Where(i => value.Length == 0 || i.Label.Contains(value, StringComparison.CurrentCultureIgnoreCase)))
        {
            Items.Add(item);
        }
    }

    [RelayCommand]
    private void Choose(SmartMenuItem? item)
    {
        if (item is null)
        {
            return;
        }

        CloseRequested?.Invoke();
        item.Run();
    }

    [RelayCommand]
    private void Commit()
    {
        if (_commit is not null)
        {
            string typed = Query;
            CloseRequested?.Invoke();
            _commit(typed);
        }
        else if (Items.Count > 0)
        {
            Choose(Items[0]);
        }
    }
}
