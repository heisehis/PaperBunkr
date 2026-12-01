using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.EventMap;

namespace Paperbunkr.App.ViewModels;

public sealed partial class EventMapViewModel : ViewModelBase
{
    public const string RelayOptionLabel = "None (relay)";

    private readonly Func<int, EventMapSource?> _load;
    private readonly Action<int, int?> _saveSpine;
    private readonly Func<int, bool, EventMapReadState?> _setRead;
    private readonly Action<int, int?> _openReader;
    private readonly Action<int> _openSeriesDetail;
    private readonly Action _showAddIssues;
    private readonly IActivityService _activity;
    private readonly Func<Func<EventMapSource?>, Task<EventMapSource?>> _runInBackground;

    private EventMapSource? _source;
    private SpineChoice _spine = SpineChoice.Relay;
    private Dictionary<string, int?> _spineOptionValues = new();
    private int _loadGeneration;
    private bool _suppressSpineWrite;
    private bool _suppressRelayout;

    public EventMapViewModel(
        Func<int, EventMapSource?>? load = null,
        Action<int, int?>? saveSpine = null,
        Func<int, bool, EventMapReadState?>? setRead = null,
        Action<int, int?>? openReader = null,
        Action<int>? openSeriesDetail = null,
        Action? showAddIssues = null,
        IActivityService? activity = null,
        Func<Func<EventMapSource?>, Task<EventMapSource?>>? runInBackground = null,
        Func<int, ContinuityMapData?>? loadContinuity = null,
        Action<int>? openEventMap = null,
        Action? showDuplicates = null)
    {
        _loadContinuity = loadContinuity ?? (id =>
        {
            using var context = PaperbunkrDb.CreateContext();
            using var gcd = Paperbunkr.Data.Gcd.GcdDataStore.TryOpen();
            return ContinuityMapLoader.LoadData(context, id, gcd);
        });
        _openEventMap = openEventMap ?? (_ => { });
        _showDuplicates = showDuplicates ?? (() => { });
        _runInBackground = runInBackground ?? (work => Task.Run(work));
        _load = load ?? (id =>
        {
            using var context = PaperbunkrDb.CreateContext();
            return EventMapLoader.Load(context, id);
        });
        _saveSpine = saveSpine ?? ((id, spine) =>
        {
            using var context = PaperbunkrDb.CreateContext();
            EventMapLoader.SaveSpine(context, id, spine);
        });
        _setRead = setRead ?? ((issueId, read) =>
        {
            using var context = PaperbunkrDb.CreateContext();
            return EventMapLoader.SetRead(context, issueId, read);
        });
        _openReader = openReader ?? ((_, _) => { });
        _openSeriesDetail = openSeriesDetail ?? (_ => { });
        _showAddIssues = showAddIssues ?? (() => { });
        _activity = activity ?? new ActivityService();
        if (load is null && loadContinuity is null) _ = LoadRoomSettingsAsync();
    }

    public event Action<int>? RevealRequested;

    public int? StoryEventId { get; private set; }

    [ObservableProperty]
    private string _eventName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSpineMode), nameof(CornerLabel), nameof(HasMap), nameof(CanFilterSpineOnly))]
    private EventMapLayoutResult _layout = EventMapLayoutResult.Empty;

    [ObservableProperty]
    private IReadOnlyList<EventMapCardViewModel> _cards = Array.Empty<EventMapCardViewModel>();

    [ObservableProperty]
    private IReadOnlyList<EventMapLaneHeader> _laneHeaders = Array.Empty<EventMapLaneHeader>();

    [ObservableProperty]
    private IReadOnlySet<int>? _relatedSet;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedCard), nameof(HasSelection))]
    private int? _selectedIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInspectorDockedOpen), nameof(FloatingInspectorFootprint))]
    private bool _isInspectorOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMap), nameof(IsEmpty))]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMap), nameof(IsEmpty))]
    private bool _hasError;

    [ObservableProperty]
    private string _errorText = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll), nameof(IsFilterSpineOnly), nameof(IsFilterHideOptional), nameof(IsFilterEventsOnly))]
    private EventMapFilter _filter = EventMapFilter.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Density))]
    private double _densityIndex = (double)EventMapDensity.Standard;

    [ObservableProperty]
    private IReadOnlyList<string> _spineOptions = Array.Empty<string>();

    public ObservableCollection<EventMapLinkViewModel> Connections { get; } = new();

    public ObservableCollection<EventMapLinkViewModel> SegmentOrder { get; } = new();

    public EventMapDensity Density => (EventMapDensity)Math.Clamp((int)Math.Round(DensityIndex), 0, 2);

    public bool IsSpineMode => Layout.IsSpineMode;

    public string CornerLabel => IsContinuityScope ? (_continuitySource?.IsPublicationOrder == true ? "Publication order" : "Events in order") : IsSpineMode ? $"Spine: {Layout.Tracks[0].SeriesName}" : "Relay";

    public bool CanFilterSpineOnly => _spine.HasSpine && !IsContinuityScope;

    public bool IsFilterAll => Filter == EventMapFilter.All;

    public bool IsFilterSpineOnly => Filter == EventMapFilter.SpineOnly;

    public bool IsFilterHideOptional => Filter == EventMapFilter.HideOptional;

    public bool IsFilterEventsOnly => Filter == EventMapFilter.EventsOnly;

    public bool IsLoaded => _source is not null;

    public bool IsEmpty => !IsLoading && !HasError && _source is { Rows.Count: 0 };

    public bool HasMap => !IsLoading && !HasError && _source is { Rows.Count: > 0 };

    public EventMapCardViewModel? SelectedCard => SelectedIndex is int i && i < Cards.Count ? Cards[i] : null;

    public bool HasSelection => SelectedCard is not null;

    public string SurfaceAutomationName => IsContinuityScope ? $"Continuity map for {EventName}" : $"Event map for {EventName}";

    partial void OnEventNameChanged(string value) => OnPropertyChanged(nameof(SurfaceAutomationName));

    public async Task LoadAsync(int storyEventId, int? reselectIssueId = null)
    {
        int generation = ++_loadGeneration;
        bool sameEvent = !IsContinuityScope && StoryEventId == storyEventId && _source is not null;
        if (!sameEvent) ResetListState();
        LeaveContinuityScope();
        IsLoading = true;
        HasError = false;

        EventMapSource? source;
        try
        {
            source = await _runInBackground(() => _load(storyEventId));
        }
        catch (Exception ex)
        {
            if (generation == _loadGeneration)
            {
                ShowLoadError(storyEventId, ex);
            }

            return;
        }

        if (generation != _loadGeneration)
        {
            return;
        }

        IsLoading = false;
        StoryEventId = storyEventId;
        source ??= new EventMapSource(storyEventId, EventName, null, Array.Empty<EventMapRow>());
        EventName = source.EventName;

        if (sameEvent && !HideRead && TryRefreshReadStatesInPlace(source))
        {
            if (reselectIssueId is int issue && Layout.IndexOfIssue(issue) is int index)
            {
                Select(index, reveal: true);
            }

            RaiseLoadState();
            return;
        }

        int? keepIssue = reselectIssueId ?? (sameEvent ? SelectedCard?.IssueId : null);
        _source = source;
        _spine = SpineResolver.Resolve(source);
        if (!sameEvent)
        {
            _suppressRelayout = true;
            Filter = EventMapFilter.All;
            DensityIndex = (double)EventMapDensity.Standard;
            _suppressRelayout = false;
            IsInspectorOpen = false;
        }

        RebuildSpineOptions();
        Relayout(keepIssue, firstView: !sameEvent || keepIssue is null);
        RaiseLoadState();
    }

    private void ShowLoadError(int storyEventId, Exception ex)
    {
        IsLoading = false;
        HasError = true;
        ErrorText = $"Couldn't load the map for this event: {ex.Message}";
        _source = null;
        Layout = EventMapLayoutResult.Empty;
        Cards = Array.Empty<EventMapCardViewModel>();
        LaneHeaders = Array.Empty<EventMapLaneHeader>();
        SelectedIndex = null;
        RelatedSet = null;
        IsInspectorOpen = false;
        _activity.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Error,
            Title = "Event map failed to load",
            Detail = $"Event {storyEventId}: {ex.Message}",
        });
        RaiseLoadState();
    }

    private void RaiseLoadState()
    {
        OnPropertyChanged(nameof(IsLoaded));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasMap));
    }

    private bool TryRefreshReadStatesInPlace(EventMapSource fresh)
    {
        if (_source is null || fresh.SpineSeriesId != _source.SpineSeriesId || fresh.Rows.Count != _source.Rows.Count
            || !(fresh.UserRelations ?? Array.Empty<(int, int, Paperbunkr.Data.Entities.RelationType)>())
                .SequenceEqual(_source.UserRelations ?? Array.Empty<(int, int, Paperbunkr.Data.Entities.RelationType)>())
            || !(fresh.SeriesRelations ?? Array.Empty<MapSeriesRelation>()).SequenceEqual(_source.SeriesRelations ?? Array.Empty<MapSeriesRelation>()))
        {
            return false;
        }

        for (int i = 0; i < fresh.Rows.Count; i++)
        {
            var a = fresh.Rows[i];
            var b = _source.Rows[i];
            if (a.MembershipId != b.MembershipId || a.Position != b.Position || a.Role != b.Role || a.SeriesId != b.SeriesId || a.FileIsMissing != b.FileIsMissing)
            {
                return false;
            }
        }

        _source = fresh;
        var byIssue = fresh.Rows.ToDictionary(r => r.MembershipId, r => r.ReadState);
        foreach (var card in Cards)
        {
            if (byIssue.TryGetValue(card.MembershipId, out var state) && card.ReadState != state)
            {
                card.ReadState = state;
            }
        }

        RefreshMatrixAndRollCall();
        UpdateStatusText();
        return true;
    }

    private EventMapFilter EffectiveFilter => Filter == EventMapFilter.SpineOnly && !_spine.HasSpine ? EventMapFilter.All : Filter;

    private void Relayout(int? keepIssueId, bool firstView = false)
    {
        if (_continuityData is not null)
        {
            RelayoutContinuity(keepIssueId, firstView);
            return;
        }

        if (_source is null)
        {
            return;
        }

        var layout = EventMapLayout.Compute(SourceForLayout(_source), _spine, EffectiveFilter, Density, IsRelayPacked, HideRead, _keptReadIssue, !ShortLanesUnfolded, _hiddenSeriesIds);
        UpdateFoldAvailability(layout.Cells.Select(c => c.Row), _spine.SeriesId);
        OnPropertyChanged(nameof(IsPackingVisible));
        Cards = layout.Cells.Select(c => new EventMapCardViewModel(c, layout.Tracks[c.Track])).ToList();
        LaneHeaders = layout.Tracks.Select(t => new EventMapLaneHeader(
            t.IsTrunk ? $"Spine · {t.SeriesName}" : t.SeriesName,
            t.SeriesName + (t.RelationLabel is null ? "" : $" · {t.RelationLabel}"), t.Count, t.ColorIndex, t.IsTrunk, layout.Metrics.TrackHeight,
            RelationLabel: t.RelationLabel)).ToList();
        Layout = layout;
        RefreshMatrixAndRollCall();
        OnPropertyChanged(nameof(IsFilteredEmpty));
        OnPropertyChanged(nameof(IsEverythingRead));

        int? index = keepIssueId is int issue ? layout.IndexOfIssue(issue) : null;
        if (index is null && firstView)
        {
            index = HideRead && layout.Cells.Count > 0 ? 0 : layout.FirstUnread();
        }

        SelectedIndex = null;
        Select(index, reveal: index is not null);
        UpdateStatusText();
    }

    private void UpdateStatusText()
    {
        if (_continuitySource is not null)
        {
            StatusText = ContinuityStatusText(_continuitySource);
            return;
        }

        if (_source is null)
        {
            StatusText = string.Empty;
            return;
        }

        int issues = _source.Rows.Count;
        int series = _source.Rows.Select(r => r.SeriesId).Distinct().Count();
        string counts = $"{issues} issue{(issues == 1 ? string.Empty : "s")} · {series} series";
        if (_spine.SeriesId is int spineId)
        {
            string name = _source.Rows.First(r => r.SeriesId == spineId).SeriesName;
            string origin = _spine.Source == SpineSource.User ? "set" : _spine.Source == SpineSource.Relation ? "from your relations" : "auto";
            StatusText = $"{counts} · spine: {name} ({origin})";
        }
        else
        {
            StatusText = _source.SpineSeriesId == SpineResolver.ForceRelay
                ? $"{counts} · relay: spine turned off"
                : $"{counts} · relay: no series matches the event name";
        }
    }

    partial void OnFilterChanged(EventMapFilter value)
    {
        if (!_suppressRelayout)
        {
            Relayout(SelectedCard?.IssueId);
        }
    }

    partial void OnDensityIndexChanged(double value)
    {
        if (!_suppressRelayout && _source is not null && Layout.Density != Density)
        {
            Relayout(SelectedCard?.IssueId);
        }
    }

    [RelayCommand]
    private void SetFilter(EventMapFilter filter) => Filter = filter;

    public void StepDensity(int delta) => DensityIndex = Math.Clamp((int)Density + Math.Sign(delta), 0, 2);

    public string SpineText
    {
        get
        {
            if (_source is null)
            {
                return string.Empty;
            }

            if (_spine.SeriesId is int id)
            {
                return _spineOptionValues.FirstOrDefault(kv => kv.Value == id).Key ?? string.Empty;
            }

            return RelayOptionLabel;
        }
        set
        {
            if (_suppressSpineWrite || _source is null || StoryEventId is not int eventId || value == SpineText)
            {
                return;
            }

            if (!_spineOptionValues.TryGetValue(value, out int? seriesId))
            {
                return;
            }

            int? relationMatch = Paperbunkr.Data.Metadata.EventSpineResolver.FindRelationMatch(
                _source.Rows.Select(r => (r.SeriesId, r.SeriesName)).ToList(), _source.UserRelations);
            int? automatic = relationMatch ?? _spine.AutoMatchSeriesId;
            int? stored = value == RelayOptionLabel
                ? SpineResolver.ForceRelay
                : seriesId == automatic ? null : seriesId;
            _saveSpine(eventId, stored);
            _source = _source with { SpineSeriesId = stored };
            _spine = SpineResolver.Resolve(_source);
            RebuildSpineOptions();
            if (!_spine.HasSpine && Filter == EventMapFilter.SpineOnly)
            {
                Filter = EventMapFilter.All;
            }
            else
            {
                Relayout(SelectedCard?.IssueId);
            }

            OnPropertyChanged(nameof(SpineText));
            OnPropertyChanged(nameof(CanFilterSpineOnly));
        }
    }

    private void RebuildSpineOptions()
    {
        var values = new Dictionary<string, int?>();
        if (_source is not null)
        {
            int? relationMatch = Paperbunkr.Data.Metadata.EventSpineResolver.FindRelationMatch(
                _source.Rows.Select(r => (r.SeriesId, r.SeriesName)).ToList(), _source.UserRelations);
            foreach (var group in _source.Rows.GroupBy(r => r.SeriesId))
            {
                string label = group.First().SeriesName + (group.Key == relationMatch
                    ? " (from relations)" : relationMatch is null && group.Key == _spine.AutoMatchSeriesId ? " (auto)" : string.Empty);
                string unique = label;
                for (int n = 2; values.ContainsKey(unique); n++)
                {
                    unique = $"{label} ({n})";
                }

                values[unique] = group.Key;
            }

            values[RelayOptionLabel] = null;
        }

        _suppressSpineWrite = true;
        _spineOptionValues = values;
        SpineOptions = values.Keys.ToList();
        OnPropertyChanged(nameof(SpineText));
        OnPropertyChanged(nameof(CanFilterSpineOnly));
        _suppressSpineWrite = false;
    }

    public void Select(int? index, bool reveal = true)
    {
        if (_keptReadIssue is int held && (index is null || index is int target && target >= 0 && target < Cards.Count && Cards[target].IssueId != held))
        {
            int? nextIssue = index is int selected && selected >= 0 && selected < Cards.Count ? Cards[selected].IssueId : null;
            _keptReadIssue = null;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Relayout(nextIssue, firstView: nextIssue is null));
        }
        if (index is int i && (i < 0 || i >= Cards.Count))
        {
            index = null;
        }

        if (SelectedCard is { } previous)
        {
            previous.IsSelected = false;
        }

        SelectedIndex = index;
        var related = index is int s ? Layout.RelatedSet(s) : null;
        RelatedSet = related;
        foreach (var card in Cards)
        {
            card.IsDimmed = related is not null && !related.Contains(card.Index);
        }

        if (SelectedCard is { } current)
        {
            current.IsSelected = true;
        }

        RefreshInspector();
        if (reveal && index is int r)
        {
            RevealRequested?.Invoke(r);
        }
    }

    public void ActivateCard(int index)
    {
        Select(index, reveal: false);
        IsInspectorOpen = SelectedCard is not null;
    }

    private void RefreshInspector()
    {
        Connections.Clear();
        SegmentOrder.Clear();
        if (SelectedIndex is not int index)
        {
            return;
        }

        var links = Layout.LinksFor(index);
        void Add(string relation, int? target)
        {
            if (target is int t)
            {
                Connections.Add(new EventMapLinkViewModel(relation, Cards[t].Title, t, RoleLabel: Cards[t].RoleLabel));
            }
        }

        Add("Follows", links.Follows);
        Add("Leads to", links.LeadsTo);
        Add("Ties into", links.TiesInto);
        Add("Previous in series", links.PreviousInSeries);
        AddContinuityLinks(Cards[index]);
        if (IsSpineMode)
        {
            foreach (int t in links.SegmentOrder)
            {
                SegmentOrder.Add(new EventMapLinkViewModel(string.Empty, Cards[t].Title, t, t == index, Cards[t].RoleLabel));
            }
        }

        OnPropertyChanged(nameof(HasConnections));
        OnPropertyChanged(nameof(HasSegmentOrder));
    }

    public bool HasConnections => Connections.Count > 0;

    public bool HasSegmentOrder => SegmentOrder.Count > 1;

    [RelayCommand]
    private void SelectLink(EventMapLinkViewModel? link)
    {
        if (link is null)
        {
            return;
        }

        if (link.EventId is int eventId)
        {
            Dispatcher.UIThread.Post(() => _openEventMap(eventId));
            return;
        }

        int target = link.Index;
        Dispatcher.UIThread.Post(() => Select(target, reveal: true));
    }

    [RelayCommand]
    private void CloseInspector()
    {
        IsInspectorOpen = false;
        if (_keptReadIssue is not null)
        {
            _keptReadIssue = null;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Relayout(null, firstView: true));
        }
    }

    [RelayCommand]
    private void OpenInspector() => IsInspectorOpen = SelectedCard is not null;

    [RelayCommand]
    private void OpenReader()
    {
        if (SelectedCard is { IsMember: true } card)
        {
            int? anchor = IsContinuityScope ? card.OwnerEventId : StoryEventId;
            if (IsContinuityScope || anchor is not null)
            {
                _openReader(card.IssueId, anchor);
            }
        }
    }

    [RelayCommand]
    private void OpenSeriesDetail()
    {
        if (SelectedCard is { } card && card.SeriesId > 0)
        {
            _openSeriesDetail(card.SeriesId);
        }
    }

    [RelayCommand]
    private void ToggleRead()
    {
        if (SelectedCard is not { IsMember: true } card || _source is null)
        {
            return;
        }

        var state = _setRead(card.IssueId, !card.IsRead);
        if (state is not EventMapReadState newState)
        {
            return;
        }

        card.ReadState = newState;
        if (HideRead && newState == EventMapReadState.Read) _keptReadIssue = card.IssueId;
        else if (newState != EventMapReadState.Read) _keptReadIssue = null;
        PatchContinuityReadState(card.IssueId, newState);
        _source = _source with
        {
            Rows = _source.Rows.Select(r => r.IssueId == card.IssueId ? r with { ReadState = newState } : r).ToList(),
        };
        foreach (var other in Cards.Where(c => c.IssueId == card.IssueId && !ReferenceEquals(c, card)))
        {
            other.ReadState = newState;
        }
        RefreshMatrixAndRollCall();
    }

    [RelayCommand]
    private void JumpToFirstUnread()
    {
        int? first = HideRead && Layout.Cells.Count > 0 ? 0 : Layout.FirstUnread();
        if (first is int index)
        {
            Select(index, reveal: true);
        }
    }

    [RelayCommand]
    private void AddIssues() => _showAddIssues();

    private bool Move(Func<int, int?> step)
    {
        if (Layout.IsEmpty)
        {
            return false;
        }

        if (SelectedIndex is not int current)
        {
            Select(Layout.FirstUnread(), reveal: true);
            return true;
        }

        if (step(current) is int target && target != current)
        {
            Select(target, reveal: true);
            return true;
        }

        return false;
    }

    public bool MoveNext() => Move(i => Layout.NearestAlongLane(i, +1));

    public bool MovePrevious() => Move(i => Layout.NearestAlongLane(i, -1));

    public bool MoveUp() => Move(i => Layout.NearestInLane(i, -1));

    public bool MoveDown() => Move(i => Layout.NearestInLane(i, +1));

    public bool MoveFirst() => Move(_ => Layout.First());

    public bool MoveLast() => Move(_ => Layout.Last());

    public bool Escape()
    {
        if (IsInspectorOpen)
        {
            IsInspectorOpen = false;
            return true;
        }

        if (SelectedIndex is not null)
        {
            Select(null, reveal: false);
            return true;
        }

        return RestoreMaximize?.Invoke() ?? false;
    }
}
