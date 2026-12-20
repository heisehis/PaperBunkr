using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.EventMap;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public enum ContinuityScreenPage
{
    None,
    Continuity,
    Event,
    Suggestions,
    Wall,
}

public partial class ContinuityScreenViewModel : ViewModelBase
{
    public Action<Paperbunkr.Data.Entities.ComicMetadataEntityKind, int, int?>? OpenEntity { get; set; }
    public Action<string>? ShowInLibrary { get; set; }
    private int? _activeEventId;
    private int? _activeContinuityId;
    private readonly Action<int> _goToSeriesDetail;
    private readonly Action<int> _goToReader;
    private readonly IActivityService _activity;
    private Action<int, int> _goToReaderInEvent = (_, _) => { };

    private IDisposable? _tileScaleSubscription;

    public ContinuityScreenViewModel(
        Action<int>? goToSeriesDetail = null,
        Action<int>? goToReader = null,
        Action<int>? goToReadingList = null,
        Action<string, string>? notify = null,
        IActivityService? activity = null,
        bool loadOnConstruction = true,
        Func<Func<object?>, Task<object?>>? runner = null,
        Func<Paperbunkr.Data.Gcd.GcdDataStore?>? openGcd = null)
    {
        _tileScaleSubscription = Services.TileScale.Subscribe(this, () => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            OnPropertyChanged(nameof(CardWidth));
            OnPropertyChanged(nameof(CoverHeight));
            OnPropertyChanged(nameof(CardHeight));
        }));
        _goToSeriesDetail = goToSeriesDetail ?? (_ => { });
        _goToReader = goToReader ?? (_ => { });
        _activity = activity ?? new ActivityService();
        var notifyAction = notify ?? ((_, _) => { });

        Navigation = new ContinuityScreenNavigation
        {
            OpenEntity = (kind, id, continuityId) => OpenEntity?.Invoke(kind, id, continuityId),
            ShowInLibrary = name => ShowInLibrary?.Invoke(name),
            OpenMapFeaturing = (kind, id) => ShowMapFeaturing(kind, id),
            GoToSeriesDetail = id => _goToSeriesDetail(id),
            GoToReader = id => _goToReader(id),
            GoToReaderInEvent = (issueId, eventId) => _goToReaderInEvent(issueId, eventId),
            GoToReadingList = goToReadingList ?? (_ => { }),
            Notify = notifyAction,
            Activity = _activity,
            OpenEvent = id => LoadEvent(id),
            TogglePin = () => TogglePinCommand.Execute(null),
            RemoveCurrent = () => RemoveCurrentCommand.Execute(null),
            OpenEventSmartFill = (id, fill) => SmartFill!.Open(id, fill),
            OpenEventMap = id =>
            {
                LoadEvent(id);
                DetailView = EventsDetailView.Map;
            },
            OpenContinuity = id => LoadContinuity(id),
            OpenSuggestions = OpenSuggestionsAt,
            DeleteEvent = DeleteEvent,
            DeleteContinuity = DeleteContinuity,
            SidebarChanged = () =>
            {
                MarkShelfDirty();
                Sidebar!.RefreshEvents();
                Sidebar.RefreshContinuities();
            },
            Runner = runner ?? (work => Task.Run(work)),
            OpenGcd = openGcd ?? (() => Paperbunkr.Data.Gcd.GcdDataStore.TryOpen()),
        };

        Sidebar = new ContinuitySidebarViewModel(() => _activeContinuityId, () => _activeEventId, DeleteContinuity, DeleteEvent);
        Suggestions = new SuggestionsChecksViewModel(notifyAction, _activity, id => LoadEvent(id), id => LoadContinuity(id), AfterIdentityWork,
            () => Sidebar.SuggestionsCount = Suggestions!.TotalCount, Sidebar.RefreshEvents);
        ContinuityPage = new ContinuityPageViewModel(Navigation);
        EventPage = new EventPageViewModel(Navigation);
        EventPage.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EventPageViewModel.HasNeighbours) || e.PropertyName == nameof(EventPageViewModel.AfterName))
            {
                EventPage!.ConnectedTiles = BuildConnectedTiles();
            }

            if (e.PropertyName == nameof(EventPageViewModel.AnyMembersSelected))
            {
                OnPropertyChanged(nameof(ShowKeyHints));
            }

            if (e.PropertyName == nameof(EventPageViewModel.HasNoMembers))
            {
                OnPropertyChanged(nameof(ShowOrderTools));
            }

            if (e.PropertyName is nameof(EventPageViewModel.PanelCard) or nameof(EventPageViewModel.IsAddingIssues))
            {
                OnPropertyChanged(nameof(ShowSidePanel));
            }
        };
        SmartFill = new EventSmartFillViewModel(() => { RefreshSidebar(); if (_activeEventId is int id) LoadEvent(id); }, activity: _activity);
        Timeline = new ContinuityTimelineViewModel(id => _goToReader(id));

        if (loadOnConstruction)
        {
            RefreshSidebar();
            RefreshContinuitiesSidebar();
        }
    }

    public ContinuityScreenNavigation Navigation { get; }
    public EventSmartFillViewModel SmartFill { get; }

    public ContinuitySidebarViewModel Sidebar { get; }

    public SuggestionsChecksViewModel Suggestions { get; }

    public ContinuityPageViewModel ContinuityPage { get; }

    public EventPageViewModel EventPage { get; }

    public ContinuityTimelineViewModel Timeline { get; }

    public Action<int, int> GoToReaderInEvent
    {
        set => _goToReaderInEvent = value ?? ((_, _) => { });
    }

    public Func<int?>? ReaderIssueId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEventSelected), nameof(IsContinuitySelected), nameof(IsSuggestionsOpen), nameof(HasPage),
        nameof(ShowEmptyPrompt), nameof(ShowEventMap), nameof(ShowFullHero), nameof(ShowDetailScroller), nameof(ActiveMap), nameof(ShowOverview), nameof(ShowTimeline), nameof(IsWallOpen), nameof(IsEventPage), nameof(IsContinuityPage))]
    private ContinuityScreenPage _page = ContinuityScreenPage.None;

    public bool IsEventSelected => Page == ContinuityScreenPage.Event;

    public bool IsContinuitySelected => Page == ContinuityScreenPage.Continuity;

    public bool IsSuggestionsOpen => Page == ContinuityScreenPage.Suggestions;

    public bool HasPage => IsEventSelected || IsContinuitySelected;

    public bool HasNothing => Sidebar.HasNoEvents && Sidebar.HasNoContinuities;

    public bool ShowEmptyPrompt => HasNothing && !IsSuggestionsOpen;

    public int? ActiveEventId => IsEventSelected ? _activeEventId : null;

    public int? ActiveContinuityId => IsContinuitySelected ? _activeContinuityId : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverviewView), nameof(IsMapView), nameof(IsTimelineView), nameof(ShowEventMap), nameof(ShowFullHero), nameof(ShowDetailScroller), nameof(ActiveMap), nameof(ShowOverview), nameof(ShowTimeline), nameof(ShowOrderTools), nameof(ShowKeyHints))]
    private EventsDetailView _detailView = EventsDetailView.Primary;

    public bool IsOverviewView => DetailView == EventsDetailView.Primary;

    public bool IsMapView => DetailView == EventsDetailView.Map;

    public bool IsTimelineView => DetailView == EventsDetailView.Timeline;

    [ObservableProperty]
    private bool _isMapMaximized;

    partial void OnIsMapMaximizedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowRail));
        OnPropertyChanged(nameof(ShowHeader));
        if (_map is not null) _map.IsMapMaximized = value;
    }

    public bool ToggleMapMaximize()
    {
        if (!ShowEventMap) return false;
        IsMapMaximized = !IsMapMaximized;
        return true;
    }

    public bool ShowOverview => HasPage && IsOverviewView;

    public bool ShowTimeline => HasPage && IsTimelineView;

    [RelayCommand]
    private void SetDetailView(EventsDetailView view) => DetailView = view;

    partial void OnDetailViewChanged(EventsDetailView value)
    {
        OnPropertyChanged(nameof(ShowSidePanel));
        if (value != EventsDetailView.Primary && !HasPage)
        {
            DetailView = EventsDetailView.Primary;
            return;
        }

        if (value == EventsDetailView.Timeline)
        {
            LoadTimelineForCurrent();
        }
        else if (value == EventsDetailView.Map)
        {
            LoadMapForCurrent(reselect: null);
        }
    }

    private void LoadTimelineForCurrent()
    {
        if (IsContinuitySelected && _activeContinuityId is int continuityId)
        {
            Timeline.LoadForContinuity(continuityId);
        }
        else if (IsEventSelected && _activeEventId is int eventId)
        {
            Timeline.LoadForEvent(eventId);
        }
    }

    public void LoadEvent(int storyEventId)
    {
        _activeEventId = storyEventId;
        _activeContinuityId = null;
        Page = ContinuityScreenPage.Event;
        Sidebar.IsSuggestionsActive = false;
        Sidebar.Tab = ContinuitySidebarTab.Events;
        EventPage.Load(storyEventId);
        Sidebar.RefreshEvents();
        Sidebar.RefreshContinuities();
        RaiseSelection();
        FollowSelection();
    }

    public void LoadContinuity(int continuityId)
    {
        _activeContinuityId = continuityId;
        _activeEventId = null;
        Page = ContinuityScreenPage.Continuity;
        Sidebar.IsSuggestionsActive = false;
        Sidebar.Tab = ContinuitySidebarTab.Continuities;
        ContinuityPage.Load(continuityId);
        Sidebar.RefreshContinuities();
        Sidebar.RefreshEvents();
        RaiseSelection();
        FollowSelection();
    }

    private void RaiseSelection()
    {
        OnPropertyChanged(nameof(ActiveEventId));
        OnPropertyChanged(nameof(ActiveContinuityId));
        OnPropertyChanged(nameof(HasNothing));
        OnPropertyChanged(nameof(ShowEmptyPrompt));
        SyncShelf();
        OnPropertyChanged(nameof(ShowOrderTools));
        OnPropertyChanged(nameof(ShowKeyHints));
    }

    private void FollowSelection()
    {
        if (IsMapView)
        {
            int? reselect = null;
            if (_mapOpenedReader)
            {
                _mapOpenedReader = false;
                reselect = ReaderIssueId?.Invoke();
            }

            LoadMapForCurrent(reselect);
        }
        else if (IsTimelineView)
        {
            LoadTimelineForCurrent();
        }
    }

    public void EnsureEventLoaded()
    {
        switch (Page)
        {
            case ContinuityScreenPage.Event when _activeEventId is int eventId:
                LoadEvent(eventId);
                return;
            case ContinuityScreenPage.Continuity when _activeContinuityId is int continuityId:
                LoadContinuity(continuityId);
                return;
            case ContinuityScreenPage.Suggestions:
            case ContinuityScreenPage.Wall:
                return;
        }

        OpenFirst();
    }

    private void OpenFirst()
    {
        Sidebar.RefreshContinuities();
        Sidebar.RefreshEvents();
        bool eventsFirst = Sidebar.Tab == ContinuitySidebarTab.Events;
        var firstContinuity = Sidebar.Continuities.FirstOrDefault();
        var firstEvent = Sidebar.Events.FirstOrDefault();
        if (eventsFirst && firstEvent is not null)
        {
            LoadEvent(firstEvent.Id);
        }
        else if (firstContinuity is not null)
        {
            LoadContinuity(firstContinuity.Id);
        }
        else if (firstEvent is not null)
        {
            LoadEvent(firstEvent.Id);
        }
        else
        {
            ShowNothing();
        }
    }

    private void ShowNothing()
    {
        _activeEventId = null;
        _activeContinuityId = null;
        Page = ContinuityScreenPage.None;
        DetailView = EventsDetailView.Primary;
        RaiseSelection();
    }

    public void RefreshSidebar()
    {
        MarkShelfDirty();
        Sidebar.RefreshEvents();
        RaiseSelection();
    }

    public void RefreshContinuitiesSidebar()
    {
        MarkShelfDirty();
        Sidebar.RefreshContinuities();
        RaiseSelection();
    }

    public void RefreshStoryEventCandidates() => Suggestions.RefreshStoryEventCandidates();

    public Task RefreshStoryEventCandidatesAsync() => Suggestions.RefreshStoryEventCandidatesAsync();

    public Task RefreshAutoLinkedUniversesAsync() => Suggestions.RefreshAutoLinkedUniversesAsync();

    public void RefreshPossibleDuplicates() => Suggestions.RefreshPossibleDuplicates();

    [RelayCommand]
    private void SelectEvent(StoryEventSummary? summary)
    {
        if (summary is not null)
        {
            if (!IsMapView)
            {
                DetailView = EventsDetailView.Primary;
            }

            LoadEvent(summary.Id);
        }
    }

    [RelayCommand]
    private void SelectContinuity(ContinuitySummary? summary)
    {
        if (summary is not null)
        {
            if (!IsMapView)
            {
                DetailView = EventsDetailView.Primary;
            }

            LoadContinuity(summary.Id);
        }
    }

    [RelayCommand]
    private void OpenSuggestions() => OpenSuggestionsAt(null);

    private void OpenSuggestionsAt(int? duplicateEventId)
    {
        _activeEventId = null;
        _activeContinuityId = null;
        DetailView = EventsDetailView.Primary;
        Page = ContinuityScreenPage.Suggestions;
        Sidebar.IsSuggestionsActive = true;
        Suggestions.FocusedDuplicateEventId = duplicateEventId;
        Suggestions.RefreshPossibleDuplicates();
        Suggestions.RefreshStoryEventCandidates();
        Sidebar.RefreshEvents();
        Sidebar.RefreshContinuities();
        RaiseSelection();
    }

    private void DeleteEvent(int storyEventId)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.StoryEvents.Find(storyEventId) is not { } storyEvent)
            {
                return;
            }

            context.StoryEvents.Remove(storyEvent);
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(() =>
        {
            Sidebar.RefreshEvents();
            if (IsEventSelected && _activeEventId == storyEventId)
            {
                _activeEventId = null;
                if (Sidebar.Events.FirstOrDefault() is { } next)
                {
                    LoadEvent(next.Id);
                }
                else
                {
                    OpenFirst();
                }
            }

            RaiseSelection();
        });
    }

    private void DeleteContinuity(int continuityId)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.Continuities.FirstOrDefault(c => c.Id == continuityId) is not { } continuity)
            {
                return;
            }

            context.Continuities.Remove(continuity);
            context.SaveChanges();
        }

        Dispatcher.UIThread.Post(() =>
        {
            Sidebar.RefreshContinuities();
            if (IsContinuitySelected && _activeContinuityId == continuityId)
            {
                _activeContinuityId = null;
                if (Sidebar.Continuities.FirstOrDefault() is { } next)
                {
                    LoadContinuity(next.Id);
                }
                else
                {
                    OpenFirst();
                }
            }

            RaiseSelection();
        });
    }

    private void AfterIdentityWork(StoryEventIdentitySweepSummary summary)
    {
        var survivorOf = summary.Merges.ToDictionary(m => m.RemovedId, m => m.SurvivorId);
        if (IsEventSelected && _activeEventId is int active && survivorOf.ContainsKey(active))
        {
            int survivor = active;
            while (survivorOf.TryGetValue(survivor, out int next))
            {
                survivor = next;
            }

            MarkShelfDirty();
            LoadEvent(survivor);
        }
        else if (IsEventSelected && _activeEventId is int open)
        {
            LoadEvent(open);
        }
        else
        {
            Sidebar.RefreshEvents();
            RaiseSelection();
        }
    }

    private EventMapViewModel? _map;
    private bool _mapOpenedReader;
    private bool? _lastMapScopeContinuity;
    private double _continuityMapScale = 1;
    private double _eventMapScale = 1;

    public EventMapViewModel Map => _map ??= CreateMap();
    internal void LeaveScreen()
    {
        CommitPendingDelete();
        _map?.ResetHiddenSeries();
    }

    private EventMapViewModel CreateMap()
    {
        var map = new EventMapViewModel(
        openReader: (issueId, eventId) =>
        {
            _mapOpenedReader = true;
            if (eventId is int anchor)
            {
                _goToReaderInEvent(issueId, anchor);
            }
            else
            {
                _goToReader(issueId);
            }
        },
        openSeriesDetail: seriesId => _goToSeriesDetail(seriesId),
        showAddIssues: ShowAddIssuesFromMap,
        activity: _activity,
        runInBackground: MapBackgroundRunner,
        openEventMap: eventId =>
        {
            LoadEvent(eventId);
            DetailView = EventsDetailView.Map;
        },
        showDuplicates: OpenSuggestions);
        map.ToggleMaximizeRequested += () => ToggleMapMaximize();
        map.Dialogs = Dialogs;
        map.IsMapMaximized = IsMapMaximized;
        map.RestoreMaximize = () =>
        {
            if (!IsMapMaximized) return false;
            IsMapMaximized = false;
            return true;
        };
        return map;
    }

    public void OpenMapFeaturing(bool continuity, int id, Paperbunkr.Data.Entities.ComicMetadataEntityKind kind, int entityId)
    {
        if (continuity) LoadContinuity(id); else LoadEvent(id);
        ShowMapFeaturing(kind, entityId);
    }

    private void ShowMapFeaturing(Paperbunkr.Data.Entities.ComicMetadataEntityKind kind, int entityId)
    {
        DetailView = EventsDetailView.Map;
        Map.SetFeaturing(kind, entityId);
    }

    public IDialogService? Dialogs { get; set; }

    internal Func<Func<EventMapSource?>, Task<EventMapSource?>>? MapBackgroundRunner { get; set; }

    public bool IsMapCreated => _map is not null;

    public bool ShowEventMap => HasPage && IsMapView;

    public bool ShowFullHero => HasPage && !IsMapView;

    public bool ShowDetailScroller => !IsMapView || !HasPage;

    public EventMapViewModel? ActiveMap => ShowEventMap ? Map : null;

    internal Task MapLoadTask { get; private set; } = Task.CompletedTask;

    private void LoadMapForCurrent(int? reselect)
    {
        bool continuity = IsContinuitySelected;
        if (_lastMapScopeContinuity != continuity)
        {
            if (_lastMapScopeContinuity is true) _continuityMapScale = Map.Scale;
            else if (_lastMapScopeContinuity is false) _eventMapScale = Map.Scale;
            Map.Scale = continuity ? _continuityMapScale : _eventMapScale;
            _lastMapScopeContinuity = continuity;
        }
        if (IsContinuitySelected && _activeContinuityId is int continuityId)
        {
            MapLoadTask = Map.LoadContinuityAsync(continuityId, reselect);
        }
        else if (IsEventSelected && _activeEventId is int eventId)
        {
            MapLoadTask = Map.LoadAsync(eventId, reselect);
        }
    }

    private void ShowAddIssuesFromMap()
    {
        DetailView = EventsDetailView.Primary;
        if (!EventPage.IsAddingIssues)
        {
            EventPage.ToggleAddIssues();
        }
    }
}
