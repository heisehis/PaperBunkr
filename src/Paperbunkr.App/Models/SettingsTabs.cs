using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Models;

public sealed record SettingsTabItem(string Key, string Title);

public sealed partial class SettingsTabs : ObservableObject
{
    public SettingsTabs(IEnumerable<SettingsTabItem> items)
    {
        Items = items.ToList();
        if (Items.Count == 0)
        {
            throw new ArgumentException("A tab strip needs at least one tab.", nameof(items));
        }

        _selected = Items[0];
    }

    public IReadOnlyList<SettingsTabItem> Items { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedKey))]
    private SettingsTabItem _selected;

    public string SelectedKey => Selected.Key;

    [RelayCommand]
    private void Choose(string? key) => Select(key);

    public bool Contains(string? key) => key is not null && Items.Any(t => t.Key == key);

    public bool Select(string? key)
    {
        var tab = key is null ? null : Items.FirstOrDefault(t => t.Key == key);
        if (tab is null)
        {
            return false;
        }

        Selected = tab;
        return true;
    }
}
