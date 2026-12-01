using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public interface IListLayoutHost
{
    WorkspaceScreen LayoutScreen { get; }

    string LayoutSelectionKey { get; }

    string CaptureLayoutJson();

    bool UsesSingleDefault => false;

    string BuiltInDefaultLayoutJson => CaptureLayoutJson();

    void ApplyLayoutJson(string json);
}

public sealed record ListLayoutRow(int Id, string Name);

public partial class ListLayoutsViewModel : ObservableObject
{
    private readonly IListLayoutHost _host;
    private readonly ListLayoutService _service;
    private readonly Action<Action> _post;
    private string? _lastJson;
    private int _suppress;

    public ListLayoutsViewModel(
        IListLayoutHost host,
        ListLayoutService? service = null,
        Action<string?, Action<string>>? promptForName = null,
        Action<Action>? post = null)
    {
        _host = host;
        _service = service ?? new ListLayoutService();
        PromptForName = promptForName ?? ((_, _) => { });
        _post = post ?? (action => Dispatcher.UIThread.Post(action));
        Layouts = new ObservableCollection<ListLayoutRow>();
    }

    public ObservableCollection<ListLayoutRow> Layouts { get; }

    public bool HasLayouts => Layouts.Count > 0;

    public bool HasReorderableLayouts => Layouts.Count > 1;

    public bool UsesSingleDefault => _host.UsesSingleDefault;

    public bool ShowSetOnAllLists => true;

    public string ApplyLayoutLabel => UsesSingleDefault ? "Set as default" : "Use here";

    public string SetOnAllLabel => UsesSingleDefault ? "All series" : "All lists";

    public string SetOnAllTip => UsesSingleDefault ? "Use on every series, including ones with their own layout" : "Set on all lists";

    public event Action? AssignmentsChanged;

    public static string SeriesKey(int seriesId) => $"series:{seriesId}";

    public bool HasAssignment(string selectionKey) => _service.GetAssignment(_host.LayoutScreen, selectionKey) is not null;

    public int? SeriesLayoutId(int seriesId)
    {
        if (_service.GetAssignment(_host.LayoutScreen, SeriesKey(seriesId)) is not { } json)
        {
            return null;
        }

        return _service.ListNamed(_host.LayoutScreen).FirstOrDefault(l => string.Equals(l.StateJson, json, StringComparison.Ordinal))?.Id;
    }

    public void UseForSeries(int seriesId, int layoutId)
    {
        if (_service.ListNamed(_host.LayoutScreen).FirstOrDefault(l => l.Id == layoutId) is not { } layout)
        {
            return;
        }

        _service.SetAssignment(_host.LayoutScreen, SeriesKey(seriesId), layout.StateJson);
        AssignmentsChanged?.Invoke();
    }

    public void FollowDefault(int seriesId)
    {
        _service.ClearAssignment(_host.LayoutScreen, SeriesKey(seriesId));
        AssignmentsChanged?.Invoke();
    }

    [RelayCommand]
    private void SetAsDefault(int id)
    {
        if (_service.ListNamed(_host.LayoutScreen).FirstOrDefault(l => l.Id == id) is not { } layout)
        {
            _post(RefreshLayouts);
            return;
        }

        _service.SetAssignment(_host.LayoutScreen, ListLayoutAssignment.DefaultKey, layout.StateJson);
        AssignmentsChanged?.Invoke();
        CloseMenuDeferred();
    }

    public Action<string?, Action<string>> PromptForName { get; set; }

    public Action? OpenListOptions { get; set; }

    public Action? OpenEditLayouts { get; set; }

    public Action? CloseMenu { get; set; }

    public Func<string, string, string, bool, Task<bool>>? Confirm { get; set; }

    public string? Initialize()
    {
        if (_service.GetAssignment(_host.LayoutScreen, ListLayoutAssignment.DefaultKey) is null)
        {
            _service.SetAssignment(_host.LayoutScreen, ListLayoutAssignment.DefaultKey, _host.CaptureLayoutJson());
        }

        RefreshLayouts();
        return _service.GetAssignment(_host.LayoutScreen, _host.LayoutSelectionKey);
    }

    public string? ResolveForSelection() =>
        _service.GetAssignment(_host.LayoutScreen, _host.LayoutSelectionKey)
        ?? _service.GetAssignment(_host.LayoutScreen, ListLayoutAssignment.DefaultKey);

    public void MarkApplied() => _lastJson = _host.CaptureLayoutJson();

    public void ApplyWithoutTracking(Action apply)
    {
        _suppress++;
        try
        {
            apply();
        }
        finally
        {
            _suppress--;
        }

        MarkApplied();
    }

    public void TrackChange()
    {
        if (_suppress > 0 || _lastJson is null)
        {
            return;
        }

        string json = _host.CaptureLayoutJson();
        if (string.Equals(json, _lastJson, StringComparison.Ordinal))
        {
            return;
        }

        _lastJson = json;
        _service.SetAssignment(_host.LayoutScreen, _host.LayoutSelectionKey, json);
    }

    public void RefreshLayouts()
    {
        Layouts.Clear();
        foreach (var layout in _service.ListNamed(_host.LayoutScreen))
        {
            Layouts.Add(new ListLayoutRow(layout.Id, layout.Name));
        }

        OnPropertyChanged(nameof(HasLayouts));
        OnPropertyChanged(nameof(HasReorderableLayouts));
    }

    [RelayCommand]
    private void ShowListOptions()
    {
        CloseMenuDeferred();
        OpenListOptions?.Invoke();
    }

    [RelayCommand]
    private void ShowEditLayouts()
    {
        CloseMenuDeferred();
        OpenEditLayouts?.Invoke();
    }

    [RelayCommand]
    private void SaveLayoutAs()
    {
        CloseMenuDeferred();
        PromptForName(null, name =>
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            _service.SaveNamed(_host.LayoutScreen, name, _host.CaptureLayoutJson());
            RefreshLayouts();
        });
    }

    [RelayCommand]
    private void ApplyLayout(int id)
    {
        if (_host.UsesSingleDefault)
        {
            SetAsDefault(id);
            return;
        }

        var layout = _service.ListNamed(_host.LayoutScreen).FirstOrDefault(l => l.Id == id);
        if (layout is null)
        {
            _post(RefreshLayouts);
            return;
        }

        ApplyToCurrentList(layout.StateJson);
        CloseMenuDeferred();
    }

    [RelayCommand]
    private void ResetToDefault()
    {
        if (_host.UsesSingleDefault)
        {
            _service.SetAssignment(_host.LayoutScreen, ListLayoutAssignment.DefaultKey, _host.BuiltInDefaultLayoutJson);
            AssignmentsChanged?.Invoke();
            CloseMenuDeferred();
            return;
        }

        _service.ClearAssignment(_host.LayoutScreen, _host.LayoutSelectionKey);
        if (_service.GetAssignment(_host.LayoutScreen, ListLayoutAssignment.DefaultKey) is { } json)
        {
            ApplyWithoutTracking(() => _host.ApplyLayoutJson(json));
        }

        CloseMenuDeferred();
    }

    [RelayCommand]
    private void RenameLayout(int id)
    {
        var row = Layouts.FirstOrDefault(l => l.Id == id);
        if (row is null)
        {
            return;
        }

        PromptForName(row.Name, name =>
        {
            _service.Rename(id, name);
            RefreshLayouts();
        });
    }

    [RelayCommand]
    private async Task DeleteLayout(int id)
    {
        var row = Layouts.FirstOrDefault(l => l.Id == id);
        if (row is null)
        {
            return;
        }

        if (Confirm is not null
            && !await Confirm($"Delete the layout \"{row.Name}\"? Lists that use it keep their own copy.", "Delete layout", "Delete", true))
        {
            return;
        }

        _service.Delete(id);

        _post(RefreshLayouts);
    }

    [RelayCommand]
    private void MoveLayoutUp(int id) => MoveLayout(id, -1);

    [RelayCommand]
    private void MoveLayoutDown(int id) => MoveLayout(id, +1);

    private void MoveLayout(int id, int delta)
    {
        var ids = Layouts.Select(l => l.Id).ToList();
        int index = ids.IndexOf(id);
        int target = index + delta;
        if (index < 0 || target < 0 || target >= ids.Count)
        {
            return;
        }

        (ids[index], ids[target]) = (ids[target], ids[index]);
        _service.Reorder(_host.LayoutScreen, ids);
        _post(RefreshLayouts);
    }

    [RelayCommand]
    private async Task SetLayoutOnAllLists(int id)
    {
        var layout = _service.ListNamed(_host.LayoutScreen).FirstOrDefault(l => l.Id == id);
        if (layout is null)
        {
            return;
        }

        if (_host.UsesSingleDefault)
        {
            if (Confirm is not null
                && !await Confirm($"Use the layout \"{layout.Name}\" on every series? Series with their own layout go back to following the default.", "Set on all series", "Set on all series", false))
            {
                return;
            }

            _service.SetOnAllLists(_host.LayoutScreen, layout.StateJson);
            AssignmentsChanged?.Invoke();
            CloseMenuDeferred();
            return;
        }

        if (Confirm is not null
            && !await Confirm($"Use the layout \"{layout.Name}\" for every list? Each list's own layout is replaced.", "Set on all lists", "Set on all lists", false))
        {
            return;
        }

        _service.SetOnAllLists(_host.LayoutScreen, layout.StateJson);
        ApplyWithoutTracking(() => _host.ApplyLayoutJson(layout.StateJson));
    }

    public void ApplyToCurrentList(string json)
    {
        _suppress++;
        try
        {
            _host.ApplyLayoutJson(json);
        }
        finally
        {
            _suppress--;
        }

        _lastJson = _host.CaptureLayoutJson();
        _service.SetAssignment(_host.LayoutScreen, _host.LayoutSelectionKey, _lastJson);
    }

    public void StoreCurrent()
    {
        _lastJson = _host.CaptureLayoutJson();
        _service.SetAssignment(_host.LayoutScreen, _host.LayoutSelectionKey, _lastJson);
    }

    public void ForgetList(string selectionKey) => _service.ClearAssignment(_host.LayoutScreen, selectionKey);

    private void CloseMenuDeferred()
    {
        if (CloseMenu is { } close)
        {
            _post(close);
        }
    }
}
