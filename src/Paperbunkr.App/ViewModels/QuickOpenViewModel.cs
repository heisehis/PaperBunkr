using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.ViewModels;

public partial class QuickOpenViewModel : ViewModelBase
{
    private readonly Action<QuickOpenEntry> _activate;
    private readonly Action _close;
    private readonly QuickOpenService _service;
    private PluginHostService? _pluginHost;

    private IReadOnlyList<QuickOpenEntry> _index = Array.Empty<QuickOpenEntry>();

    public QuickOpenViewModel(Action<QuickOpenEntry> activate, Action close, QuickOpenService? service = null)
    {
        _activate = activate;
        _close = close;
        _service = service ?? new QuickOpenService();
    }

    public void AttachHost(PluginHostService host) => _pluginHost = host;

    public async Task<(string CommandName, string Text)?> RunPluginCommandAsync(string commandKey)
    {
        var command = _pluginHost?.Engine.AllCommands.FirstOrDefault(c => c.Key == commandKey && (c.Hook == PluginHooks.QuickOpenHtml || c.Hook == PluginHooks.QuickOpenUI));
        if (_pluginHost is null || command?.Environment is null)
        {
            return null;
        }

        var result = await _pluginHost.RunCommandAsync(command, new QuickOpenHookGlobals { Environment = command.Environment, Query = Query }).ConfigureAwait(true);
        if (!result.Success)
        {
            return (command.Name, $"({result.Error?.Message})");
        }

        string text = PluginInfoPanelSample.RenderText(result.ReturnValue as string, isHtml: command.Hook == PluginHooks.QuickOpenHtml);
        return (command.Name, string.IsNullOrEmpty(text) ? "(no result)" : text);
    }

    public Func<IReadOnlyList<QuickOpenEntry>>? ContextEntries { get; set; }

    public ObservableCollection<QuickOpenEntry> Results { get; } = new();

    public event Action? Opened;

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private int _selectedIndex;

    public QuickOpenEntry? SelectedEntry =>
        SelectedIndex >= 0 && SelectedIndex < Results.Count ? Results[SelectedIndex] : null;

    public bool HasNoMatches => Query.Length > 0 && Results.Count == 0;

    partial void OnSelectedIndexChanged(int value) => OnPropertyChanged(nameof(SelectedEntry));

    partial void OnQueryChanged(string value) => Rerank();

    public void Open()
    {
        var index = _service.BuildIndex().ToList();

        if (_pluginHost is not null)
        {
            foreach (var command in _pluginHost.Engine.GetCommands(PluginHooks.QuickOpenHtml).Concat(_pluginHost.Engine.GetCommands(PluginHooks.QuickOpenUI)))
            {
                index.Add(new QuickOpenEntry(QuickOpenKind.PluginCommand, null, command.Name, null, "Apps", null, command.Key));
            }
        }

        if (ContextEntries?.Invoke() is { Count: > 0 } context)
        {
            index.RemoveAll(e => e.Key is not null && context.Any(c => c.Kind == e.Kind && c.Key == e.Key));
            index.InsertRange(0, context);
        }

        _index = index;
        Query = string.Empty;
        Rerank();
        Opened?.Invoke();
    }

    public void MoveSelection(int delta)
    {
        if (Results.Count == 0)
        {
            return;
        }

        SelectedIndex = Math.Clamp(SelectedIndex + delta, 0, Results.Count - 1);
    }

    public void ActivateSelected()
    {
        if (SelectedEntry is { } entry)
        {
            _activate(entry);
            _close();
        }
    }

    private void Rerank()
    {
        Results.Clear();
        foreach (var entry in QuickOpenMatcher.Rank(Query, _index))
        {
            Results.Add(entry);
        }

        SelectedIndex = 0;
        OnPropertyChanged(nameof(SelectedEntry));
        OnPropertyChanged(nameof(HasNoMatches));
    }
}
