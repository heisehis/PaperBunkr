using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed record DismissedFindingRow(string Key, string Label);

public sealed partial class CollectionGapsViewModel : ObservableObject
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Action<Action> _defer;

    public CollectionGapsViewModel(Func<PaperbunkrDbContext>? contextFactory = null, Action<Action>? defer = null)
    {
        _contextFactory = contextFactory ?? PaperbunkrDb.CreateContext;
        _defer = defer ?? (action => Dispatcher.UIThread.Post(action));
    }

    public Action<int>? OpenSeries { get; set; }

    public ObservableCollection<CollectionGapRow> Rows { get; } = new();

    public ObservableCollection<DismissedFindingRow> Dismissed { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderDetail))]
    private bool _isScanned;

    public bool HasRows => Rows.Count > 0;

    public bool HasDismissed => Dismissed.Count > 0;

    public bool IsClean => IsScanned && Rows.Count == 0;

    public string HeaderDetail => !IsScanned
        ? "· Not scanned yet"
        : Rows.Count == 0 ? "· No gaps" : $"· {Rows.Count:N0} series";

    public string DismissedHeader => $"Dismissed · {Dismissed.Count:N0}";

    public void EnsureScanned()
    {
        if (!IsScanned)
        {
            Scan();
        }
    }

    [RelayCommand]
    private void Scan()
    {
        using var context = _contextFactory();
        var dismissedKeys = HealthDismissals.KeysFor(context, HealthDismissals.CollectionGap);

        Rows.Clear();
        foreach (var row in CollectionGapResolver.ForLibrary(context).Where(r => !dismissedKeys.Contains(r.DismissalKey)))
        {
            Rows.Add(row);
        }

        Dismissed.Clear();
        foreach (var row in HealthDismissals.RowsFor(context, HealthDismissals.CollectionGap))
        {
            Dismissed.Add(new DismissedFindingRow(row.Key, row.Label ?? row.Key));
        }

        IsScanned = true;
        NotifyCounts();
    }

    [RelayCommand]
    private void Open(CollectionGapRow? row)
    {
        if (row is not null)
        {
            OpenSeries?.Invoke(row.SeriesId);
        }
    }

    [RelayCommand]
    private void NotAGap(CollectionGapRow? row)
    {
        if (row is null)
        {
            return;
        }

        string label = $"{row.SeriesName} - missing {row.Missing}";
        using (var context = _contextFactory())
        {
            HealthDismissals.Dismiss(context, HealthDismissals.CollectionGap, row.DismissalKey, label);
        }

        _defer(() =>
        {
            Rows.Remove(row);
            Dismissed.Insert(0, new DismissedFindingRow(row.DismissalKey, label));
            NotifyCounts();
        });
    }

    [RelayCommand]
    private void Restore(DismissedFindingRow? row)
    {
        if (row is null)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            HealthDismissals.Restore(context, HealthDismissals.CollectionGap, row.Key);
        }

        _defer(Scan);
    }

    private void NotifyCounts()
    {
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(HasDismissed));
        OnPropertyChanged(nameof(IsClean));
        OnPropertyChanged(nameof(HeaderDetail));
        OnPropertyChanged(nameof(DismissedHeader));
    }
}
