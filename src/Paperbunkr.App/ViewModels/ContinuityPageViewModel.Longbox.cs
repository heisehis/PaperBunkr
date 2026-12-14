using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.Data;

namespace Paperbunkr.App.ViewModels;

public partial class ContinuityPageViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalReadLabel), nameof(TotalLabel), nameof(StageEyebrow), nameof(StageColorIndex), nameof(HasShelfEvents), nameof(ShowNoEventsNote), nameof(IsSeriesSection))]
    private ContinuityShelfItem? _shelfItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStorySection), nameof(IsSeriesSection))]
    private string _section = "All";

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renameText = string.Empty;

    public System.Collections.ObjectModel.ObservableCollection<StoryStop> Stops { get; } = new();

    private bool _stopsHooked;

    partial void OnShelfItemChanged(ContinuityShelfItem? value)
    {
        if (!_stopsHooked)
        {
            _stopsHooked = true;
            EventsInOrder.CollectionChanged += (_, _) => RebuildStops();
        }

        RebuildStops();
    }

    private void RebuildStops()
    {
        Stops.Clear();
        var shelf = ShelfItem?.Events.ToDictionary(e => e.Id) ?? new System.Collections.Generic.Dictionary<int, EventShelfItem>();
        string label = "Starts here";
        foreach (var row in EventsInOrder)
        {
            shelf.TryGetValue(row.EventId, out var item);
            var tile = new WallTile(row.EventId, row.Name, row.Years, row.CountLabel, row.ReadFraction, item?.CoverKey,
                System.Math.Abs(row.EventId - 1) % 8, false, item?.Nodes ?? System.Array.Empty<StoryNode>());
            Stops.Add(new StoryStop(row, tile, label));
            label = row.LinkBelow ?? "Then";
        }
    }

    [RelayCommand]
    private void OpenStop(StoryStop? stop)
    {
        if (stop is not null)
        {
            OpenEventCommand.Execute(stop.Row);
        }
    }

    public bool IsStorySection => Section is "All" or "Story";

    public bool IsSeriesSection => Section is "All" or "Series" || (Section == "Story" && ShowNoEventsNote);

    public bool HasShelfEvents => ShelfItem?.Events.Count > 0;

    public bool ShowNoEventsNote => ShelfItem is { Events.Count: 0 };

    public string TotalReadLabel => (ShelfItem?.Read ?? 0).ToString();

    public string TotalLabel => $"/ {ShelfItem?.Total ?? 0}";

    public int StageColorIndex => ContinuityId is int id ? System.Math.Abs(id - 1) % 8 : 0;

    public string StageEyebrow
    {
        get
        {
            var item = ShelfItem;
            if (item is null)
            {
                return "CONTINUITY";
            }

            string series = item.Runs.Count == 1 ? "1 series" : $"{item.Runs.Count} series";
            string events = item.Events.Count == 1 ? "1 event" : $"{item.Events.Count} events";
            return string.Join(" · ", System.Array.FindAll(new[] { "Continuity", item.Publisher, item.Designation, series, events },
                s => !string.IsNullOrWhiteSpace(s))).ToUpperInvariant();
        }
    }

    [RelayCommand]
    private void BeginRename()
    {
        RenameText = Name;
        IsRenaming = true;
    }

    [RelayCommand]
    private void CancelRename() => IsRenaming = false;

    [RelayCommand]
    private void CommitRename()
    {
        if (!IsRenaming)
        {
            return;
        }

        IsRenaming = false;
        string name = RenameText.Trim();
        if (name.Length == 0 || name == Name || ContinuityId is not int id)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.Continuities.Find(id) is { } continuity)
            {
                continuity.Name = name;
                context.SaveChanges();
            }
        }

        Dispatcher.UIThread.Post(() =>
        {
            _nav.SidebarChanged();
            _nav.OpenContinuity(id);
        });
    }

    [RelayCommand]
    private void RemoveContinuity() => Dispatcher.UIThread.Post(_nav.RemoveCurrent);

    [RelayCommand]
    private void OpenRiverEvent(int eventId) => _nav.OpenEvent(eventId);
}
