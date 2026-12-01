using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public sealed partial class PluginLogPaneViewModel : ViewModelBase
{
    public const int MaxLines = 200;

    private readonly string _pluginKey;
    private readonly PluginLogFiles _files;
    private readonly IFilePickerService _clipboard;
    private DispatcherTimer? _timer;

    public PluginLogPaneViewModel(string pluginKey, PluginLogFiles files, IFilePickerService clipboard)
    {
        _pluginKey = pluginKey;
        _files = files;
        _clipboard = clipboard;
        Refresh();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private string _text = string.Empty;

    public bool IsEmpty => Text.Length == 0;

    public void Refresh()
    {
        string next = string.Join(Environment.NewLine, _files.ReadTail(_pluginKey, MaxLines));
        if (next != Text)
        {
            Text = next;
        }
    }

    public void Start()
    {
        if (_timer is not null)
        {
            return;
        }

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
    }

    [RelayCommand]
    private async Task Copy()
    {
        if (!IsEmpty)
        {
            await _clipboard.SetClipboardTextAsync(Text);
        }
    }

    [RelayCommand]
    private void Clear()
    {
        _files.Clear(_pluginKey);
        Refresh();
    }
}
