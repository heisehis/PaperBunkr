using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.ViewModels;

public enum ShortcutDeviceFilter
{
    All,
    KeyboardMouse,
    Controller,
}

public partial class ShortcutsEditorViewModel : ViewModelBase
{
    private readonly IInputService _input;
    private readonly IFilePickerService _filePicker;
    private readonly Action<string, string> _showToast;
    private bool _syncQueued;
    private bool _rebuildQueued;
    private string? _selectedActionId;

    public ShortcutsEditorViewModel(IInputService input, IFilePickerService filePicker, Action<string, string> showToast)
    {
        _input = input;
        _filePicker = filePicker;
        _showToast = showToast;
        Groups = new ObservableCollection<ShortcutGroupViewModel>();
        FilteredGroups = new ObservableCollection<ShortcutFilteredGroup>();
        _input.BindingsChanged += OnBindingsChanged;
        Refresh();
    }

    public ObservableCollection<ShortcutGroupViewModel> Groups { get; }

    public ObservableCollection<ShortcutFilteredGroup> FilteredGroups { get; }

    [ObservableProperty]
    private bool _hasNoMatches;

    [ObservableProperty]
    private string? _conflictError;

    public bool HasConflictError => !string.IsNullOrEmpty(ConflictError);

    partial void OnConflictErrorChanged(string? value) => OnPropertyChanged(nameof(HasConflictError));

    [ObservableProperty]
    private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => RebuildFiltered();

    [ObservableProperty]
    private ShortcutDeviceFilter _deviceFilter = ShortcutDeviceFilter.All;

    partial void OnDeviceFilterChanged(ShortcutDeviceFilter value)
    {
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterKeyboardMouse));
        OnPropertyChanged(nameof(IsFilterController));
        RebuildFiltered();
    }

    public bool IsFilterAll => DeviceFilter == ShortcutDeviceFilter.All;

    public bool IsFilterKeyboardMouse => DeviceFilter == ShortcutDeviceFilter.KeyboardMouse;

    public bool IsFilterController => DeviceFilter == ShortcutDeviceFilter.Controller;

    [ObservableProperty]
    private bool _customisedOnly;

    partial void OnCustomisedOnlyChanged(bool value) => RebuildFiltered();

    [RelayCommand]
    private void SetDeviceFilter(ShortcutDeviceFilter filter) => DeviceFilter = filter;

    [RelayCommand]
    private void ToggleCustomisedOnly() => CustomisedOnly = !CustomisedOnly;

    private bool FiltersActive => SearchText.Trim().Length > 0 || DeviceFilter != ShortcutDeviceFilter.All || CustomisedOnly;

    [ObservableProperty]
    private ShortcutRowViewModel? _selectedRow;

    partial void OnSelectedRowChanged(ShortcutRowViewModel? value) => OnPropertyChanged(nameof(HasSelection));

    public bool HasSelection => SelectedRow is not null;

    public void SelectRow(ShortcutRowViewModel? row)
    {
        if (ReferenceEquals(row, SelectedRow))
        {
            return;
        }

        if (SelectedRow is { } previous)
        {
            previous.IsSelected = false;
        }

        SelectedRow = row;
        if (row is not null)
        {
            row.IsSelected = true;
            _selectedActionId = row.ActionId;
        }

        if (FiltersActive)
        {
            QueueRebuild();
        }
    }

    public void SelectGroupByTag(string tag)
    {
        var group = Groups.FirstOrDefault(g => string.Equals(g.Tag, tag, StringComparison.Ordinal));
        if (group is null || group.Rows.Count == 0)
        {
            return;
        }

        SearchText = string.Empty;
        DeviceFilter = ShortcutDeviceFilter.All;
        CustomisedOnly = false;
        SelectRow(group.Rows[0]);
    }

    public void Refresh()
    {
        Groups.Clear();
        foreach (var group in _input.Actions.All.GroupBy(info => info.Group))
        {
            Groups.Add(new ShortcutGroupViewModel(group.Key, group.Select(info => new ShortcutRowViewModel(info, _input, SelectRow)).ToList()));
        }

        var rows = Groups.SelectMany(g => g.Rows).ToList();
        SelectedRow = null;
        var selected = rows.FirstOrDefault(r => r.ActionId == _selectedActionId) ?? rows.FirstOrDefault();
        if (selected is not null)
        {
            selected.IsSelected = true;
            _selectedActionId = selected.ActionId;
        }

        SelectedRow = selected;
        RecomputeConflicts();
        RebuildFiltered();
    }

    internal void RebuildFiltered()
    {
        var terms = SearchText.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var matched = Groups.ToDictionary(g => g, g => g.Rows.Where(r => Matches(r, terms)).ToHashSet());

        bool anyMatch = matched.Values.Any(rows => rows.Count > 0);
        var next = new List<ShortcutFilteredGroup>();
        foreach (var group in Groups)
        {
            var rows = group.Rows.Where(r => matched[group].Contains(r) || (anyMatch && ReferenceEquals(r, SelectedRow))).ToList();
            if (rows.Count > 0)
            {
                next.Add(new ShortcutFilteredGroup(group, rows));
            }
        }

        HasNoMatches = !anyMatch;

        if (next.Count == FilteredGroups.Count && next.Zip(FilteredGroups).All(pair => pair.First.SameContentAs(pair.Second)))
        {
            return;
        }

        FilteredGroups.Clear();
        foreach (var group in next)
        {
            FilteredGroups.Add(group);
        }
    }

    private bool Matches(ShortcutRowViewModel row, string[] terms)
    {
        if (CustomisedOnly && !row.IsCustomised)
        {
            return false;
        }

        bool deviceOk = DeviceFilter switch
        {
            ShortcutDeviceFilter.KeyboardMouse => row.Chips.Any(c => !c.IsPad),
            ShortcutDeviceFilter.Controller => row.Chips.Any(c => c.IsPad),
            _ => true,
        };
        return deviceOk && row.MatchesSearch(terms);
    }

    private void QueueRebuild()
    {
        if (_rebuildQueued)
        {
            return;
        }

        _rebuildQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _rebuildQueued = false;
            RebuildFiltered();
        });
    }

    private void OnBindingsChanged(object? sender, EventArgs e)
    {
        if (_syncQueued)
        {
            return;
        }

        _syncQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _syncQueued = false;
            SyncAll();
        });
    }

    internal void SyncAll()
    {
        foreach (var row in Groups.SelectMany(g => g.Rows))
        {
            row.Sync();
        }

        RecomputeConflicts();
        RebuildFiltered();
    }

    [RelayCommand]
    private async Task ImportLayout()
    {
        string? path = await _filePicker.PickOpenFileAsync("Import Keyboard Shortcuts", "json", "Keyboard Shortcut Layout");
        if (path is null)
        {
            return;
        }

        int applied;
        try
        {
            applied = KeymapLayoutIO.Import(_input, path);
        }
        catch (InvalidDataException ex)
        {
            _showToast("Couldn't import keyboard shortcuts", ex.Message);
            return;
        }

        SyncAll();
        _showToast("Keyboard shortcuts imported", $"Applied {applied} binding{(applied == 1 ? "" : "s")}.");
    }

    [RelayCommand]
    private async Task ExportLayout()
    {
        string? path = await _filePicker.PickSaveFileAsync("Export Keyboard Shortcuts", "paperbunkr-shortcuts.json", "json", "Keyboard Shortcut Layout");
        if (path is null)
        {
            return;
        }

        KeymapLayoutIO.Export(_input, path);
        _showToast("Keyboard shortcuts exported", $"Saved to {path}.");
    }

    [RelayCommand]
    private void ResetAll()
    {
        _input.ResetAll();
        SyncAll();
        _showToast("Keyboard shortcuts reset", "Every shortcut is back to its default.");
    }

    private void RecomputeConflicts()
    {
        var rows = Groups.SelectMany(g => g.Rows).ToList();
        var byAction = rows.ToDictionary(r => r.ActionId, StringComparer.Ordinal);
        foreach (var row in rows)
        {
            row.ClearConflicts();
        }

        string? first = null;
        foreach (var row in rows)
        {
            foreach (var chip in row.Chips)
            {
                foreach (var conflict in _input.FindConflicts(row.Action, chip.Binding))
                {
                    if (!byAction.TryGetValue(conflict.Other.Id, out var other))
                    {
                        continue;
                    }

                    row.AddConflict(other, chip);
                    other.AddConflict(row, other.Chips.FirstOrDefault(c => c.Binding == chip.Binding) ?? chip);
                    first ??= $"\"{chip.Label}\" is assigned to both \"{row.Label}\" and \"{other.Label}\".";
                }
            }
        }

        ConflictError = first;
    }
}

public sealed class ShortcutGroupViewModel
{
    public ShortcutGroupViewModel(string title, IReadOnlyList<ShortcutRowViewModel> rows)
    {
        Title = title;
        Rows = rows;
        Tag = TagFor(title);
    }

    public string Title { get; }

    public string Caption => Title.ToUpperInvariant();

    public IReadOnlyList<ShortcutRowViewModel> Rows { get; }

    public string Tag { get; }

    public static string TagFor(string title)
    {
        var words = new System.Text.StringBuilder();
        bool upperNext = false;
        foreach (char c in title)
        {
            if (!char.IsLetterOrDigit(c))
            {
                upperNext = words.Length > 0;
                continue;
            }

            words.Append(upperNext ? char.ToUpperInvariant(c) : words.Length == 0 ? char.ToLowerInvariant(c) : c);
            upperNext = false;
        }

        return "shortcuts." + words;
    }
}

public sealed class ShortcutFilteredGroup
{
    public ShortcutFilteredGroup(ShortcutGroupViewModel group, IReadOnlyList<ShortcutRowViewModel> rows)
    {
        Group = group;
        Rows = rows;
    }

    public ShortcutGroupViewModel Group { get; }

    public IReadOnlyList<ShortcutRowViewModel> Rows { get; }

    public string Caption => Group.Caption;

    public string Tag => Group.Tag;

    public string CountText => Rows.Count == Group.Rows.Count ? Rows.Count.ToString() : $"{Rows.Count} of {Group.Rows.Count}";

    public bool SameContentAs(ShortcutFilteredGroup other) =>
        ReferenceEquals(Group, other.Group) && Rows.SequenceEqual(other.Rows);
}

public sealed partial class ShortcutChip : ObservableObject
{
    public ShortcutChip(InputBinding binding) => Binding = binding;

    public InputBinding Binding { get; }

    public string Label => InputBindingDisplay.Format(Binding);

    public bool IsPad => Binding.Device == InputDevice.Gamepad;

    public bool IsLocked => Binding.Kind == InputBindingKind.Pad && GamepadInputs.IsAxis(Binding.Pad);

    public bool IsRemovable => !IsLocked;

    [ObservableProperty]
    private bool _isConflicted;
}

public sealed record ShortcutConflictInfo(ShortcutRowViewModel Other, string BindingLabel, string Message, bool Shadows);

public partial class ShortcutRowViewModel : ViewModelBase
{
    private readonly InputActionInfo _info;
    private readonly IInputService _input;
    private readonly Action<ShortcutRowViewModel>? _select;

    public ShortcutRowViewModel(InputActionInfo info, IInputService input, Action<ShortcutRowViewModel>? select = null)
    {
        _info = info;
        _input = input;
        _select = select;
        Chips = new ObservableCollection<ShortcutChip>(input.GetBindings(info.Action).Select(b => new ShortcutChip(b)));
        Conflicts = new ObservableCollection<ShortcutConflictInfo>();
        Defaults = info.Defaults.Select(b => new ShortcutChip(b)).ToList();
        UpdateDerivedState();
    }

    public string ActionId => _info.Id;

    public InputAction Action => _info.Action;

    public string Label => _info.Label;

    public string Group => _info.Group;

    public ObservableCollection<ShortcutChip> Chips { get; }

    public IReadOnlyList<ShortcutChip> Defaults { get; }

    public string ScopeText => InputScopeDisplay.Describe(_info.Scope, _info.Context);

    public string Subtitle => $"{_info.Group} · {ScopeText}";

    public bool CanCapture => _info.Kind == InputActionKind.Button;

    public bool HasNoBindings => Chips.Count == 0;

    public ShortcutChip? SummaryChip => Chips.FirstOrDefault();

    public string SummaryLabel => SummaryChip?.Label ?? "Not set";

    public bool SummaryIsPad => SummaryChip?.IsPad == true;

    public bool HasExtra => Chips.Count > 1;

    public string ExtraText => Chips.Count > 1 ? $"+{Chips.Count - 1}" : string.Empty;

    [ObservableProperty]
    private bool _isCustomised;

    [ObservableProperty]
    private bool _isConflicted;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isCapturing;

    public ObservableCollection<ShortcutConflictInfo> Conflicts { get; }

    public bool HasConflictDetails => Conflicts.Count > 0;

    [RelayCommand]
    private void Select() => _select?.Invoke(this);

    [RelayCommand]
    private void SelectConflictOther(ShortcutConflictInfo conflict) => Dispatcher.UIThread.Post(() => conflict.Other.Select());

    [RelayCommand]
    private void BeginCapture() => IsCapturing = CanCapture;

    [RelayCommand]
    private void CancelCapture() => Dispatcher.UIThread.Post(() => IsCapturing = false);

    [RelayCommand]
    private void AddBinding(InputBinding binding)
    {
        Dispatcher.UIThread.Post(() => IsCapturing = false);
        var current = _input.GetBindings(_info.Action);
        if (!binding.IsDefined || current.Contains(binding))
        {
            return;
        }

        _input.SetBindings(_info.Action, [.. current, binding]);
    }

    [RelayCommand]
    private void RemoveChip(ShortcutChip chip) =>
        _input.SetBindings(_info.Action, _input.GetBindings(_info.Action).Where(b => b != chip.Binding).ToList());

    [RelayCommand]
    private void ResetRow() => _input.ResetBindings(_info.Action);

    internal bool MatchesSearch(string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        string haystack = $"{Label} {Group} {string.Join(' ', Chips.Select(c => c.Label))}";
        return terms.All(t => haystack.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    internal void ClearConflicts()
    {
        IsConflicted = false;
        Conflicts.Clear();
        foreach (var chip in Chips)
        {
            chip.IsConflicted = false;
        }

        OnPropertyChanged(nameof(HasConflictDetails));
    }

    internal void AddConflict(ShortcutRowViewModel other, ShortcutChip chip)
    {
        IsConflicted = true;
        chip.IsConflicted = true;
        if (Conflicts.Any(c => ReferenceEquals(c.Other, other) && c.BindingLabel == chip.Label))
        {
            return;
        }

        bool otherAlways = other._info.Context == InputContext.Always;
        bool thisAlways = _info.Context == InputContext.Always;
        bool shadows = otherAlways && !thisAlways;
        string message = shadows
            ? $"\"{chip.Label}\" is also bound to \"{other.Label}\", which is always available, so it can take the press instead of this action."
            : thisAlways && !otherAlways
                ? $"\"{chip.Label}\" is also bound to \"{other.Label}\" ({other.ScopeText}). This action is always available, so it can take the press from that one."
                : $"\"{chip.Label}\" is also bound to \"{other.Label}\", and both can be active at the same time.";
        Conflicts.Add(new ShortcutConflictInfo(other, chip.Label, message, shadows));
        OnPropertyChanged(nameof(HasConflictDetails));
    }

    public void Sync()
    {
        var current = _input.GetBindings(_info.Action);
        if (!current.SequenceEqual(Chips.Select(c => c.Binding)))
        {
            Chips.Clear();
            foreach (var binding in current)
            {
                Chips.Add(new ShortcutChip(binding));
            }
        }

        UpdateDerivedState();
    }

    private void UpdateDerivedState()
    {
        IsCustomised = !Chips.Select(c => c.Binding).SequenceEqual(_info.Defaults);
        OnPropertyChanged(nameof(HasNoBindings));
        OnPropertyChanged(nameof(SummaryChip));
        OnPropertyChanged(nameof(SummaryLabel));
        OnPropertyChanged(nameof(SummaryIsPad));
        OnPropertyChanged(nameof(HasExtra));
        OnPropertyChanged(nameof(ExtraText));
    }
}
