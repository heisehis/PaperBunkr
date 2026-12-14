using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ContinuityScreenViewModel
{
    private const int PaletteSize = 8;
    private static readonly TimeSpan UndoWindow = TimeSpan.FromSeconds(7);

    private IReadOnlyList<EventShelfItem> _eventShelf = Array.Empty<EventShelfItem>();
    private IReadOnlyList<ContinuityShelfItem> _continuityShelf = Array.Empty<ContinuityShelfItem>();
    private bool _shelfDirty = true;
    private bool _viewSettingsLoaded;
    private bool _railShowsContinuities;
    private (bool IsContinuity, int Id, string Name)? _pendingDelete;
    private DispatcherTimer? _deleteTimer;

    public Action<ToastRequest>? ShowToast { get; set; }

    public Action<ToastRequest>? CloseToast { get; set; }

    public Action? CommandBoxRequested { get; set; }

    public Action? ThemeToggleRequested { get; set; }

    public ObservableCollection<RailItem> RailItems { get; } = new();

    public ObservableCollection<WallGroup> WallGroups { get; } = new();

    public IReadOnlyList<EventShelfItem> EventShelfItems => _eventShelf;

    public IReadOnlyList<ContinuityShelfItem> ContinuityShelfItems => _continuityShelf;

    [ObservableProperty]
    private bool _isCastKind;

    public CastScreenViewModel? Cast { get; set; }

    public Action? CastRequested { get; set; }

    public Action? LeaveCastRequested { get; set; }

    partial void OnIsCastKindChanged(bool value) => RaiseKind();

    public bool IsEventsKind => !IsCastKind && Sidebar.IsEventsTab;

    public bool IsContinuityKind => !IsCastKind && Sidebar.IsContinuitiesTab;

    public bool ShowRail => !IsCastKind && !IsMapMaximized;

    public bool ShowHeader => IsCastKind || !IsMapMaximized;

    public int KindIndex => IsCastKind ? 2 : Sidebar.IsContinuitiesTab ? 0 : 1;

    public string AllLabel => IsEventsKind ? "All events" : "All continuities";

    public string AllCountLabel => RailItems.Count.ToString();

    public bool ShowKeyHints => IsEventSelected && !IsSuggestionsOpen && !IsWallOpen && !EventPage.AnyMembersSelected;

    public bool ShowOrderTools => IsEventSelected && IsOverviewView && !EventPage.HasNoMembers;

    public int ReviewCount => Sidebar.SuggestionsCount;

    public bool HasReviewCount => ReviewCount > 0;

    public bool IsWallOpen => Page == ContinuityScreenPage.Wall;

    public bool IsEventPage => IsEventSelected;

    public bool IsContinuityPage => IsContinuitySelected;

    [ObservableProperty]
    private string _wallSearch = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WallTypeLabel))]
    private string _wallType = "All types";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WallSortLabel))]
    private EventWallSort _wallSort = EventWallSort.Name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardWidth), nameof(CoverHeight), nameof(CardHeight))]
    private string _coverSize = "Medium";

    public string WallTypeLabel => WallType;

    public string WallSortLabel => $"Sort: {SortName(WallSort)}";

    public double CardWidth => (CoverSize switch { "Small" => 104, "Large" => 172, _ => 128 }) * Services.TileScale.Factor;

    public double CoverHeight => CardWidth * 1.5;

    public double CardHeight => CoverHeight + 52;

    public bool HasNoShelfItems => IsEventsKind ? _eventShelf.Count == 0 : _continuityShelf.Count == 0;

    public bool IsWallEmpty => WallGroups.Count == 0;

    public EventShelfItem? ActiveShelfEvent => IsEventSelected ? _eventShelf.FirstOrDefault(e => e.Id == _activeEventId) : null;

    public ContinuityShelfItem? ActiveShelfContinuity => IsContinuitySelected ? _continuityShelf.FirstOrDefault(c => c.Id == _activeContinuityId) : null;

    public static string SortName(EventWallSort sort) => sort switch
    {
        EventWallSort.Year => "Year",
        EventWallSort.MostIssues => "Most issues",
        EventWallSort.ClosestToDone => "Closest to done",
        _ => "Name",
    };

    partial void OnWallSearchChanged(string value) => RebuildWall();

    partial void OnWallTypeChanged(string value) => RebuildWall();

    partial void OnWallSortChanged(EventWallSort value) => RebuildWall();

    partial void OnCoverSizeChanged(string value)
    {
        EventPage.CardWidth = CardWidth;
        if (!_viewSettingsLoaded)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().EventsCoverSize = value;
        context.SaveChanges();
    }

    public void MarkShelfDirty() => _shelfDirty = true;

    public void RefreshShelf()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (!_viewSettingsLoaded)
            {
                if (context.GetOrCreateAppSettings().EventsCoverSize is { Length: > 0 } size)
                {
                    CoverSize = size;
                }

                _viewSettingsLoaded = true;
            }

            var events = EventShelf.LoadEvents(context);
            var continuities = EventShelf.LoadContinuities(context, events);
            if (_pendingDelete is { } pending)
            {
                events = pending.IsContinuity ? events : events.Where(e => e.Id != pending.Id).ToList();
                continuities = pending.IsContinuity ? continuities.Where(c => c.Id != pending.Id).ToList() : continuities;
            }

            _eventShelf = events;
            _continuityShelf = continuities;
        }

        _shelfDirty = false;
        RebuildRail();
        RebuildWall();
        OnPropertyChanged(nameof(EventShelfItems));
        OnPropertyChanged(nameof(ContinuityShelfItems));
        OnPropertyChanged(nameof(ActiveShelfContinuity));
        OnPropertyChanged(nameof(ActiveShelfEvent));
        OnPropertyChanged(nameof(HasNoShelfItems));
        ContinuityPage.ShelfItem = ActiveShelfContinuity;
    }

    private IReadOnlyList<ConnectedTile> BuildConnectedTiles()
    {
        var shelf = _eventShelf.ToDictionary(e => e.Id);
        var links = EventPage.Follows.Select(n => (n.EventId, "Before this"))
            .Concat(EventPage.FollowedBy.Select(n => (n.EventId, "Then")))
            .Concat(EventPage.AllConnections.Select(c => (c.OtherEventId, c.RelationLabel)));
        return links.DistinctBy(l => l.Item1)
            .Where(l => shelf.ContainsKey(l.Item1))
            .Select(l => new ConnectedTile(Tile(shelf[l.Item1]), l.Item2))
            .ToList();
    }

    private void SyncShelf()
    {
        bool unknownSelection = (IsEventSelected && ActiveShelfEvent is null) || (IsContinuitySelected && ActiveShelfContinuity is null);
        if (_shelfDirty || unknownSelection)
        {
            RefreshShelf();
        }
        else if (_railShowsContinuities != IsContinuityKind)
        {
            RaiseKind();
            RebuildRail();
            RebuildWall();
        }
        else
        {
            foreach (var item in RailItems)
            {
                item.IsActive = IsActiveItem(item.Id);
            }

            OnPropertyChanged(nameof(ActiveShelfContinuity));
            OnPropertyChanged(nameof(ActiveShelfEvent));
        }

        ContinuityPage.ShelfItem = ActiveShelfContinuity;
        ContinuityPage.Section = ContinuitySection;
        EventPage.CardWidth = CardWidth;
        EventPage.ConnectedTiles = BuildConnectedTiles();
        OnPropertyChanged(nameof(IsWallOpen));
        OnPropertyChanged(nameof(ReviewCount));
        OnPropertyChanged(nameof(HasReviewCount));
        OnPropertyChanged(nameof(ShowSidePanel));
    }

    public bool ShowSidePanel => IsEventSelected && ShowOverview && (EventPage.HasPanelCard || EventPage.IsAddingIssues);

    private bool IsActiveItem(int id) => IsEventsKind
        ? IsEventSelected && _activeEventId == id
        : IsContinuitySelected && _activeContinuityId == id;

    private void RebuildRail()
    {
        _railShowsContinuities = IsContinuityKind;
        RailItems.Clear();
        var items = IsEventsKind
            ? _eventShelf
                .OrderByDescending(e => e.IsPinned)
                .ThenByDescending(e => e.IsReading)
                .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(e => new RailItem
                {
                    Id = e.Id,
                    Name = e.Name,
                    CountLabel = $"{e.Read}/{e.Total}",
                    ColorIndex = ColorOf(e.Id),
                    IsPinned = e.IsPinned,
                })
            : _continuityShelf.Select(c => new RailItem
            {
                Id = c.Id,
                Name = c.Name,
                CountLabel = c.Events.Count == 1 ? "1 event" : $"{c.Events.Count} events",
                ColorIndex = ColorOf(c.Id),
            });
        foreach (var item in items)
        {
            item.IsActive = IsActiveItem(item.Id);
            RailItems.Add(item);
        }

        OnPropertyChanged(nameof(AllCountLabel));
        OnPropertyChanged(nameof(AllLabel));
    }

    private static int ColorOf(int id) => Math.Abs(id - 1) % PaletteSize;

    private void RebuildWall()
    {
        WallGroups.Clear();
        string query = WallSearch.Trim();
        bool Matches(string name) => query.Length == 0 || name.Contains(query, StringComparison.CurrentCultureIgnoreCase);

        if (IsContinuityKind)
        {
            var tiles = _continuityShelf.Where(c => Matches(c.Name)).Select(c => new WallTile(
                c.Id,
                c.Name,
                string.Join(" · ", new[] { c.Publisher, c.Designation }.Where(s => !string.IsNullOrWhiteSpace(s))),
                $"{(c.Runs.Count == 1 ? "1 series" : $"{c.Runs.Count} series")} · {(c.Events.Count == 1 ? "1 event" : $"{c.Events.Count} events")}",
                c.Total == 0 ? 0 : (double)c.Read / c.Total,
                c.Events.Select(e => e.CoverKey).FirstOrDefault(k => k is not null) ?? c.Runs.Select(r => r.CoverKey).FirstOrDefault(k => k is not null),
                ColorOf(c.Id),
                true,
                c.Events.SelectMany(e => e.Nodes).ToList())).ToList();
            tiles.Add(NewTile("New continuity", true));
            WallGroups.Add(new WallGroup("Continuities", tiles.Count - 1, tiles));
        }
        else
        {
            IEnumerable<EventShelfItem> list = _eventShelf.Where(e => Matches(e.Name)
                && (WallType == "All types" || e.Types.Any(t => EventShelfItem.FormatType(t) == WallType)));
            list = WallSort switch
            {
                EventWallSort.Year => list.OrderBy(e => e.Year ?? int.MaxValue).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase),
                EventWallSort.MostIssues => list.OrderByDescending(e => e.Total).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase),
                EventWallSort.ClosestToDone => list.OrderByDescending(e => e.Progress).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase),
                _ => list.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase),
            };
            var all = list.ToList();
            Add("Reading now", all.Where(e => e.IsReading));
            Add("Not started", all.Where(e => e.Read == 0));
            Add("Finished", all.Where(e => e.IsFinished));
            if (WallGroups.Count > 0)
            {
                var last = WallGroups[^1];
                WallGroups[^1] = last with { Tiles = last.Tiles.Append(NewTile("New event", false)).ToList() };
            }
        }

        OnPropertyChanged(nameof(IsWallEmpty));

        void Add(string name, IEnumerable<EventShelfItem> items)
        {
            var tiles = items.Select(Tile).ToList();
            if (tiles.Count > 0)
            {
                WallGroups.Add(new WallGroup(name, tiles.Count, tiles));
            }
        }
    }

    private static WallTile NewTile(string name, bool continuity) =>
        new(0, name, string.Empty, string.Empty, 0, null, 0, continuity, Array.Empty<StoryNode>(), IsNewTile: true);

    public WallTile Tile(EventShelfItem e) => new(
        e.Id,
        e.Name,
        string.Join(" · ", new[] { e.TypeLabel, e.Year?.ToString(), e.Total == 1 ? "1 issue" : $"{e.Total} issues" }.Where(s => !string.IsNullOrEmpty(s))),
        e.IsFinished ? "Finished" : e.Read == 0 ? "Not started" : $"{e.Read} read, {e.Total - e.Read} to go",
        e.Progress,
        e.CoverKey,
        ColorOf(e.Id),
        false,
        e.Nodes);

    public bool IsStoryTab => IsOverviewView && ContinuitySection == "Story";

    public bool IsSeriesTab => IsOverviewView && ContinuitySection == "Series";

    [ObservableProperty]
    private string _continuitySection = "Story";

    partial void OnContinuitySectionChanged(string value)
    {
        ContinuityPage.Section = value;
        OnPropertyChanged(nameof(IsStoryTab));
        OnPropertyChanged(nameof(IsSeriesTab));
    }

    [RelayCommand]
    private void ShowTab(string tab)
    {
        switch (tab)
        {
            case "map":
                DetailView = EventsDetailView.Map;
                break;
            case "timeline":
                DetailView = EventsDetailView.Timeline;
                break;
            case "series":
                ContinuitySection = "Series";
                DetailView = EventsDetailView.Primary;
                break;
            case "story":
                ContinuitySection = "Story";
                DetailView = EventsDetailView.Primary;
                break;
            default:
                DetailView = EventsDetailView.Primary;
                break;
        }

        OnPropertyChanged(nameof(IsStoryTab));
        OnPropertyChanged(nameof(IsSeriesTab));
    }

    [RelayCommand]
    private void ShowKind(string kind)
    {
        if (kind == "Cast")
        {
            if (CastRequested is { } request)
            {
                request();
            }
            else
            {
                IsCastKind = true;
            }

            return;
        }

        if (IsCastKind)
        {
            LeaveCastRequested?.Invoke();
            IsCastKind = false;
        }

        var tab = kind == "Continuities" ? ContinuitySidebarTab.Continuities : ContinuitySidebarTab.Events;
        bool wall = IsWallOpen;
        Sidebar.Tab = tab;
        RaiseKind();
        RebuildRail();
        RebuildWall();
        if (wall)
        {
            return;
        }

        var first = RailItems.FirstOrDefault();
        if (first is null)
        {
            ShowNothing();
        }
        else
        {
            OpenItem(first.Id);
        }
    }

    private void RaiseKind()
    {
        OnPropertyChanged(nameof(IsEventsKind));
        OnPropertyChanged(nameof(IsContinuityKind));
        OnPropertyChanged(nameof(KindIndex));
        OnPropertyChanged(nameof(ShowRail));
        OnPropertyChanged(nameof(ShowHeader));
        OnPropertyChanged(nameof(AllLabel));
        OnPropertyChanged(nameof(HasNoShelfItems));
    }

    [RelayCommand]
    private void OpenItem(int id)
    {
        DetailView = DetailView == EventsDetailView.Map ? EventsDetailView.Map : EventsDetailView.Primary;
        if (IsEventsKind)
        {
            LoadEvent(id);
        }
        else
        {
            LoadContinuity(id);
        }
    }

    [RelayCommand]
    private void OpenTile(WallTile? tile)
    {
        if (tile is null)
        {
            return;
        }

        if (!tile.IsContinuity)
        {
            Sidebar.Tab = ContinuitySidebarTab.Events;
        }
        else
        {
            Sidebar.Tab = ContinuitySidebarTab.Continuities;
        }

        RaiseKind();
        DetailView = EventsDetailView.Primary;
        if (tile.IsContinuity)
        {
            LoadContinuity(tile.Id);
        }
        else
        {
            LoadEvent(tile.Id);
        }
    }

    [RelayCommand]
    private void ToggleWall()
    {
        if (IsWallOpen)
        {
            Page = ContinuityScreenPage.None;
            EnsureEventLoaded();
            return;
        }

        DetailView = EventsDetailView.Primary;
        Page = ContinuityScreenPage.Wall;
        Sidebar.IsSuggestionsActive = false;
        RefreshShelf();
        RaiseSelection();
    }

    [RelayCommand]
    private void ToggleReview()
    {
        if (IsSuggestionsOpen)
        {
            Page = ContinuityScreenPage.None;
            EnsureEventLoaded();
            return;
        }

        OpenSuggestionsAt(null);
    }

    public void StepItem(int direction)
    {
        if (RailItems.Count == 0)
        {
            return;
        }

        int index = RailItems.ToList().FindIndex(r => r.IsActive);
        int next = index < 0 ? 0 : (index + direction + RailItems.Count) % RailItems.Count;
        OpenItem(RailItems[next].Id);
    }

    [RelayCommand]
    private void Surprise()
    {
        if (_eventShelf.Count == 0)
        {
            return;
        }

        var unstarted = _eventShelf.Where(e => e.Read == 0 && e.Total > 0).ToList();
        var pool = unstarted.Count > 0 ? unstarted : _eventShelf.ToList();
        var pick = pool[Random.Shared.Next(pool.Count)];
        Sidebar.Tab = ContinuitySidebarTab.Events;
        RaiseKind();
        DetailView = EventsDetailView.Primary;
        LoadEvent(pick.Id);
        ShowToast?.Invoke(new ToastRequest("Surprise me", $"How about {pick.Name}?") { Expires = true });
    }

    [RelayCommand]
    private void TogglePin()
    {
        if (!IsEventSelected || _activeEventId is not int id)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.StoryEvents.Find(id) is not { } storyEvent)
            {
                return;
            }

            storyEvent.IsPinned = !storyEvent.IsPinned;
            context.SaveChanges();
        }

        RefreshShelf();
    }

    [RelayCommand]
    private void RemoveCurrent()
    {
        if (IsEventSelected && ActiveShelfEvent is { } e)
        {
            RequestDelete(false, e.Id, e.Name);
        }
        else if (IsContinuitySelected && ActiveShelfContinuity is { } c)
        {
            RequestDelete(true, c.Id, c.Name);
        }
    }

    private void RequestDelete(bool continuity, int id, string name)
    {
        CommitPendingDelete();
        _pendingDelete = (continuity, id, name);
        RefreshShelf();
        var next = RailItems.FirstOrDefault();
        if (next is null)
        {
            ShowNothing();
        }
        else
        {
            OpenItem(next.Id);
        }

        var toast = new ToastRequest("Deleted", $"“{name}”", ToastSeverity.Info,
            new[] { new ToastAction("Undo", UndoDeleteCommand) }) { Expires = true };
        ShowToast?.Invoke(toast);
        _deleteTimer?.Stop();
        _deleteTimer = new DispatcherTimer { Interval = UndoWindow };
        _deleteTimer.Tick += (_, _) => CommitPendingDelete();
        _deleteTimer.Start();
    }

    [RelayCommand]
    private void UndoDelete()
    {
        if (_pendingDelete is not { } pending)
        {
            return;
        }

        _deleteTimer?.Stop();
        _pendingDelete = null;
        RefreshShelf();
        Sidebar.Tab = pending.IsContinuity ? ContinuitySidebarTab.Continuities : ContinuitySidebarTab.Events;
        RaiseKind();
        RebuildRail();
        OpenItem(pending.Id);
    }

    public bool HasPendingDelete => _pendingDelete is not null;

    public void CommitPendingDelete()
    {
        _deleteTimer?.Stop();
        if (_pendingDelete is not { } pending)
        {
            return;
        }

        _pendingDelete = null;
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (pending.IsContinuity)
            {
                if (context.Continuities.Find(pending.Id) is { } continuity)
                {
                    context.Continuities.Remove(continuity);
                }
            }
            else if (context.StoryEvents.Find(pending.Id) is { } storyEvent)
            {
                context.StoryEvents.Remove(storyEvent);
            }

            context.SaveChanges();
        }

        Sidebar.RefreshEvents();
        Sidebar.RefreshContinuities();
        MarkShelfDirty();
        SyncShelf();
    }
}
