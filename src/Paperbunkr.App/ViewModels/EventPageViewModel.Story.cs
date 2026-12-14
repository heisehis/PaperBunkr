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
using Paperbunkr.App.Services.EventMap;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class EventPageViewModel
{
    private bool _layoutLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoverHeight))]
    private double _cardWidth = 128;

    public double CoverHeight => CardWidth * 1.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConnectedTiles))]
    private IReadOnlyList<ConnectedTile> _connectedTiles = Array.Empty<ConnectedTile>();

    public bool HasConnectedTiles => ConnectedTiles.Count > 0;

    [ObservableProperty]
    private IReadOnlyList<StoryNode> _story = Array.Empty<StoryNode>();

    [ObservableProperty]
    private IReadOnlyList<StoryLane> _lanes = Array.Empty<StoryLane>();

    [ObservableProperty]
    private int _nextUpIndex = -1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBeatsLayout), nameof(IsCoversLayout), nameof(IsRowsLayout), nameof(LayoutIndex))]
    private EventsLayout _layout = EventsLayout.Beats;

    [ObservableProperty]
    private bool _showMissing = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPanelCard))]
    private EventCard? _panelCard;

    public ObservableCollection<EventCard> Cards { get; } = new();
    public ObservableCollection<EventBeatView> Beats { get; } = new();
    public ObservableCollection<EventActView> Acts { get; } = new();

    public bool IsBeatsLayout => Layout == EventsLayout.Beats;
    public bool IsCoversLayout => Layout == EventsLayout.Covers;
    public bool IsRowsLayout => Layout == EventsLayout.Rows;
    public int LayoutIndex => (int)Layout;
    public bool HasPanelCard => PanelCard is not null;
    public string PanelPosition => PanelCard is { } c ? $"Issue {c.Position} of {Story.Count}" : string.Empty;

    public int ReadCount => EventStory.ReadCount(Story);
    public int OwnedCount => EventStory.OwnedCount(Story);
    public string ReadCountLabel => ReadCount.ToString();
    public string OwnedCountLabel => $"/ {OwnedCount}";
    public string TimeLeftLabel => OwnedCount == 0 ? string.Empty
        : ReadCount == OwnedCount ? "finished"
        : $"about {EventStory.HoursLeft(Story):0.#} h left";

    public StoryNode? NextUp => NextUpIndex >= 0 && NextUpIndex < Story.Count ? Story[NextUpIndex] : null;
    public string ContinueButtonLabel => NextUp is { } n ? $"{(ReadCount > 0 ? "Continue" : "Start")} · {n.Label}" : "Read again";
    public bool HasStory => Story.Count > 0;

    public int MissingCount => Story.Count(n => n.IsMissing && !n.IsWanted);
    public bool HasMissing => MissingCount > 0;
    public string MissingChip => $"{MissingCount} missing · Want";
    public string RoleChip => RoleSuggestionCount == 1 ? "1 role to confirm" : $"{RoleSuggestionCount} roles to confirm";
    public bool HasPossibleDuplicate => _possibleDuplicate is not null;

    public string BeforeName => Follows.FirstOrDefault()?.Name ?? string.Empty;
    public string AfterName => FollowedBy.FirstOrDefault()?.Name ?? "Link the next one";
    public bool HasBefore => Follows.Count > 0;

    [ObservableProperty]
    private int? _soloSeriesId;

    [ObservableProperty]
    private int? _hoveredIssueId;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renameText = string.Empty;

    public int StageColorIndex => EventId is int id ? Math.Abs(id - 1) % 8 : 0;

    public string YearLabel => Story.Where(n => n.Year > 0).Select(n => n.Year).Min()?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    public string Eyebrow => string.Join(" · ", new[] { HasEventTypes ? string.Join(" · ", EventTypes) : "Event", SourceLabel }
        .Where(s => !string.IsNullOrEmpty(s))).ToUpperInvariant();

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
        if (name.Length == 0 || name == Name || EventId is not int eventId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.StoryEvents.Find(eventId) is { } storyEvent)
            {
                storyEvent.Name = name;
                context.SaveChanges();
            }
        }

        ReloadAfterClick();
    }

    [RelayCommand]
    private void ShowNeedsReview() => Filter = EventMemberFilter.NeedsReview;

    [RelayCommand]
    private void OpenDuplicate() => _nav.OpenSuggestions(EventId);

    [RelayCommand]
    private void OpenTileEvent(WallTile? tile)
    {
        if (tile is not null)
        {
            int id = tile.Id;
            Dispatcher.UIThread.Post(() => _nav.OpenEvent(id));
        }
    }

    [RelayCommand]
    private void OpenBefore() => OpenNeighbour(Follows.FirstOrDefault());

    [RelayCommand]
    private void OpenAfter()
    {
        if (FollowedBy.FirstOrDefault() is { } next)
        {
            OpenNeighbour(next);
        }
        else
        {
            RelatedEventsExpanded = true;
            IsConnectingEvent = true;
            SelectedRelationTypeOption = RelationTypeOptions.First(o => o.Type == RelationType.Sequel);
            ScrollToPanelRequested?.Invoke("related");
        }
    }

    [RelayCommand]
    private void TogglePin() => _nav.TogglePin();

    [RelayCommand]
    private void RemoveEvent() => Dispatcher.UIThread.Post(_nav.RemoveCurrent);

    private void LoadStory(PaperbunkrDbContext context, int storyEventId, bool switched)
    {
        if (!_layoutLoaded)
        {
            _layoutLoaded = true;
            if (Enum.TryParse<EventsLayout>(context.GetOrCreateAppSettings().EventsLayout, out var saved))
            {
                Layout = saved;
            }
        }

        if (switched)
        {
            PanelCard = null;
            SoloSeriesId = null;
            IsRenaming = false;
        }

        Story = EventShelf.LoadStory(context, storyEventId);
        Lanes = EventStory.Lanes(Story);
        NextUpIndex = EventStory.NextUp(Story);
        RaiseStoryState();
    }

    internal void RaiseStoryState()
    {
        foreach (string name in new[]
        {
            nameof(ReadCount), nameof(OwnedCount), nameof(ReadCountLabel), nameof(OwnedCountLabel), nameof(TimeLeftLabel),
            nameof(NextUp), nameof(ContinueButtonLabel), nameof(HasStory), nameof(MissingCount), nameof(HasMissing),
            nameof(MissingChip), nameof(RoleChip), nameof(HasPossibleDuplicate), nameof(BeforeName), nameof(AfterName), nameof(HasBefore),
            nameof(PanelPosition), nameof(StageColorIndex), nameof(YearLabel), nameof(Eyebrow),
        })
        {
            OnPropertyChanged(name);
        }
    }

    partial void OnShowMissingChanged(bool value) => RebuildCards();

    partial void OnLayoutChanged(EventsLayout value)
    {
        if (!_layoutLoaded)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        context.GetOrCreateAppSettings().EventsLayout = value.ToString();
        context.SaveChanges();
    }

    [RelayCommand]
    private void SetLayout(string layout)
    {
        if (Enum.TryParse<EventsLayout>(layout, out var parsed))
        {
            Layout = parsed;
        }
    }

    private bool PassesNode(StoryNode node, EventMemberRowViewModel? row)
    {
        if (node.IsGhost)
        {
            return ShowMissing && Filter is EventMemberFilter.All or EventMemberFilter.Unread;
        }

        return row is null || Passes(row);
    }

    private void RebuildCards()
    {
        var rows = Members.GroupBy(m => m.Member.IssueId).ToDictionary(g => g.Key, g => g.First());
        var lanes = Lanes.Select((l, i) => (l.SeriesId, i)).ToDictionary(x => x.SeriesId, x => x.i);
        int? current = PanelCard?.IssueId;

        Cards.Clear();
        for (int i = 0; i < Story.Count; i++)
        {
            var node = Story[i];
            var row = node.IsGhost ? null : rows.GetValueOrDefault(node.IssueId);
            if (row is not null && row.SelectedRole != node.Role)
            {
                node = node with { Role = row.SelectedRole };
            }

            if (!PassesNode(node, row))
            {
                continue;
            }

            Cards.Add(new EventCard
            {
                Node = node,
                Row = row,
                Position = i + 1,
                ColorIndex = lanes.GetValueOrDefault(node.SeriesId),
                IsNextUp = i == NextUpIndex,
                IsSelected = row?.IsSelected ?? false,
                IsCurrent = current == node.IssueId,
            });
        }

        var byIssue = Cards.ToDictionary(c => c.IssueId);
        Beats.Clear();
        foreach (var beat in EventStory.Beats(Cards.Select(c => c.Node).ToList()))
        {
            var all = beat.All.Select(n => byIssue[n.IssueId]).ToList();
            Beats.Add(new EventBeatView($"BEAT {beat.Number}", all[0], all.Skip(1).ToList(),
                all.Where(c => c.IsOwned).All(c => c.IsRead), all.Any(c => c.IsNextUp)));
        }

        Acts.Clear();
        foreach (var act in EventStory.Acts(Cards.Select(c => c.Node).ToList()))
        {
            var cards = act.Nodes.Select(n => byIssue[n.IssueId]).ToList();
            Acts.Add(new EventActView(act.Name, $"{cards.Count(c => c.IsRead)} of {cards.Count(c => c.IsOwned)} read", cards));
        }

        if (current is int open)
        {
            PanelCard = byIssue.GetValueOrDefault(open) ?? PanelCard;
        }

        OnPropertyChanged(nameof(HasNoVisibleMembers));
        RaiseStoryState();
    }

    [RelayCommand]
    private void ShowCard(EventCard? card)
    {
        if (card is null)
        {
            return;
        }

        if (AnyMembersSelected)
        {
            ToggleCardSelection(card);
            return;
        }

        IsAddingIssues = false;
        foreach (var c in Cards)
        {
            c.IsCurrent = ReferenceEquals(c, card);
        }

        PanelCard = card;
        OnPropertyChanged(nameof(PanelPosition));
    }

    public EventCard? CardFor(int issueId) => Cards.FirstOrDefault(c => c.IssueId == issueId);

    [RelayCommand]
    private void ClosePanel()
    {
        foreach (var c in Cards)
        {
            c.IsCurrent = false;
        }

        PanelCard = null;
    }

    [RelayCommand]
    private void ReadCard(EventCard? card)
    {
        if (card is { IsOwned: true } && EventId is int eventId)
        {
            _nav.GoToReaderInEvent(card.IssueId, eventId);
        }
    }

    [RelayCommand]
    private void ReadStory()
    {
        var node = NextUp ?? Story.FirstOrDefault(n => n.IsOwned);
        if (node is not null && EventId is int eventId)
        {
            _nav.GoToReaderInEvent(node.IssueId, eventId);
        }
    }

    [RelayCommand]
    private void ToggleCardRead(EventCard? card)
    {
        if (card is not { IsOwned: true })
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            EventMapLoader.SetRead(context, card.IssueId, !card.IsRead);
        }

        ReloadAfterClick();
    }

    [RelayCommand]
    private void ToggleCardSelection(EventCard? card)
    {
        if (card?.Row is not { } row)
        {
            return;
        }

        ToggleMemberSelection(row);
        foreach (var c in Cards)
        {
            c.IsSelected = c.Row?.IsSelected ?? false;
        }
    }

    [RelayCommand]
    private void ClearCardSelection()
    {
        ClearMemberSelection();
        foreach (var c in Cards)
        {
            c.IsSelected = false;
        }
    }

    [RelayCommand]
    private void MarkSelectionRead()
    {
        var issues = Members.Where(m => MemberSelection.SelectedIds.Contains(m.Id)).Select(m => m.Member.IssueId).ToList();
        if (issues.Count == 0)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (int issueId in issues)
            {
                EventMapLoader.SetRead(context, issueId, true);
            }
        }

        MemberSelection.Clear();
        RaiseSelectionState();
        ReloadAfterClick();
    }

    [RelayCommand]
    private void ReadSelection()
    {
        var first = Cards.FirstOrDefault(c => c.IsSelected);
        ReadCard(first);
    }

    [RelayCommand]
    private void SetPanelRole(string role)
    {
        if (PanelCard?.Row is { } row && Enum.TryParse<EventMembershipRole>(role, out var parsed))
        {
            row.SetRoleCommand.Execute(parsed);
            ReloadAfterClick();
        }
    }

    [RelayCommand]
    private void AcceptCardRole(EventCard? card)
    {
        if (card?.Row is { HasRoleSuggestion: true } row)
        {
            row.AcceptSuggestionCommand.Execute(null);
            ReloadAfterClick();
        }
    }

    [RelayCommand]
    private void DismissCardRole(EventCard? card)
    {
        if (card?.Row is { HasRoleSuggestion: true } row)
        {
            row.DismissSuggestionCommand.Execute(null);
            ReloadAfterClick();
        }
    }

    [RelayCommand]
    private void MoveCardEarlier(EventCard? card)
    {
        card?.Row?.MoveUpCommand.Execute(null);
    }

    [RelayCommand]
    private void MoveCardLater(EventCard? card)
    {
        card?.Row?.MoveDownCommand.Execute(null);
    }

    public void MoveCardTo(EventCard source, EventCard target)
    {
        if (source.Row is not { } from || target.Row is not { } to || ReferenceEquals(source, target))
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            EventMembershipResolver.Move(context, from.Member.Id, to.Member.Id);
        }

        ReloadAfterClick();
    }

    [RelayCommand]
    private void RemoveCard(EventCard? card)
    {
        if (card?.Row is { } row)
        {
            if (PanelCard?.IssueId == card.IssueId)
            {
                PanelCard = null;
            }

            row.RemoveCommand.Execute(null);
        }
    }

    [RelayCommand]
    private void OpenCardSeries(EventCard? card)
    {
        if (card is { IsOwned: true })
        {
            _nav.GoToSeriesDetail(card.Node.SeriesId);
        }
    }

    [RelayCommand]
    private void WantCard(EventCard? card)
    {
        if (card?.Node.Ghost is not { } ghost || EventId is not int eventId)
        {
            return;
        }

        if (ghost is { Kind: EventGhostKind.OwnedNotMember, OwnedIssueId: int issueId })
        {
            using (var context = PaperbunkrDb.CreateContext())
            {
                EventMembershipResolver.AddMember(context, eventId, issueId, SelectedRole);
            }

            ReloadAfterClick();
            return;
        }

        if (!card.IsWanted)
        {
            Want(new[] { ghost });
        }
    }

    [RelayCommand]
    private void WantAllMissing() => Want(Story.Where(n => n.IsMissing && !n.IsWanted).Select(n => n.Ghost!).ToList());

    private void Want(IReadOnlyList<EventGhost> ghosts)
    {
        if (ghosts.Count == 0)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            var result = EventWantedRequester.Request(context, ghosts);
            string detail = result.Unmatched.Count == 0
                ? $"{result.Requested} added to Wanted."
                : $"{result.Requested} added to Wanted. Not matched: {string.Join(", ", result.Unmatched)}";
            _nav.Notify("Wanted", detail);
        }

        ReloadAfterClick();
    }
}
