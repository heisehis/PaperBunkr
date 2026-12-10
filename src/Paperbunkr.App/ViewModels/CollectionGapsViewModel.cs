using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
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

    public IDialogService? Dialogs { get; set; }

    public Action<string, string>? ShowToast { get; set; }

    public Func<PaperbunkrDbContext, ComicProvider, IComicVineClient?> CreateClient { get; set; } =
        (context, provider) => ComicProviderFactory.Create(context, provider);

    [RelayCommand]
    private async Task RequestAsync(CollectionGapRow? row)
    {
        if (row?.MissingNumbers is not { Count: > 0 } numbers)
        {
            return;
        }

        GapRequestPlan plan;
        using (var context = _contextFactory())
        {
            plan = GapRequestService.Plan(context, row.SeriesId, row.SeriesName, numbers);
        }

        var preview = new RequestPreview(new[] { plan.ToPreviewGroup() });
        if (Dialogs is not null)
        {
            int answer = await Dialogs.ShowAsync(new ConfirmDialogRequest(
                preview.Message,
                "Request missing issues",
                preview.Lines(),
                preview.HasAnythingToAdd ? preview.ConfirmLabel : "Close",
                preview.HasAnythingToAdd ? "Cancel" : null));
            if (answer != 0)
            {
                return;
            }
        }

        if (!preview.HasAnythingToAdd)
        {
            return;
        }

        try
        {
            GapRequestResult result;
            using (var context = _contextFactory())
            {
                result = await GapRequestService.RequestAsync(context, plan, provider => CreateClient(context, provider), CancellationToken.None);
            }

            string requested = result.Requested == 1 ? "1 issue" : $"{result.Requested} issues";
            ShowToast?.Invoke("Wanted", result.NotInCatalog == 0
                ? $"Requested {requested} of {row.SeriesName}."
                : $"Requested {requested} of {row.SeriesName}. {result.NotInCatalog} of the numbers aren't listed by the source.");
        }
        catch (ComicVineException ex)
        {
            ShowToast?.Invoke("Couldn't request the missing issues", ex.Message);
        }
    }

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
