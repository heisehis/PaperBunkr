using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.ViewModels;

public sealed partial class SaveTracker : ObservableObject
{
    private static readonly HashSet<string> Transient = new(StringComparer.Ordinal)
    {
        "StatusMessage", "StatusIsError", "HasComicVineKey", "HasMetronLogin", "ProviderCacheSummary", "UnfinishedScrapeText",
        "ReviewQueueCount", "LastScrapeText", "IsProwlarrConnected", "IsQBittorrentConnected", "ApiKeyWatermark", "QBittorrentPasswordWatermark",
        "HasSavedApiKey", "HasSavedQBittorrentPassword", "RenameTemplateOriginal", "RenameTemplateUpgradeFailed",
    };

    private readonly HashSet<string> _changed = new(StringComparer.Ordinal);
    private readonly object _owner;
    private int _quiet;

    public SaveTracker(INotifyPropertyChanged owner)
    {
        _owner = owner;
        owner.PropertyChanged += OnOwnerChanged;
    }

    public int Count => _changed.Count;

    public bool HasChanges => _changed.Count > 0;

    public string Label => Count == 1 ? "1 unsaved change" : $"{Count} unsaved changes";

    public IDisposable Quiet()
    {
        _quiet++;
        return new QuietScope(this);
    }

    public void Reset()
    {
        _changed.Clear();
        Notify();
    }

    private void OnOwnerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_quiet > 0 || string.IsNullOrEmpty(e.PropertyName) || Transient.Contains(e.PropertyName))
        {
            return;
        }

        var property = _owner.GetType().GetProperty(e.PropertyName, BindingFlags.Public | BindingFlags.Instance);
        if (property is null || !property.CanWrite || property.SetMethod?.IsPublic != true)
        {
            return;
        }

        if (_changed.Add(e.PropertyName))
        {
            Notify();
        }
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(Label));
    }

    private sealed class QuietScope(SaveTracker tracker) : IDisposable
    {
        public void Dispose()
        {
            tracker._quiet--;
            if (tracker._quiet == 0)
            {
                tracker.Reset();
            }
        }
    }
}
