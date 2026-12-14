using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public partial class SmartScreenViewModel
{
    private readonly Dictionary<(SmartListTargetKind, int), SmartResultCard> _cards = new();
    private readonly HashSet<int> _selectedIds = new();
    private SmartListCondition? _blockingRule;

    public ObservableCollection<SmartResultCard> Cards { get; } = new();

    public SmartResultCard? FanFront => Cards.Count > 0 ? Cards[0] : null;

    public SmartResultCard? FanMiddle => Cards.Count > 1 ? Cards[1] : null;

    public SmartResultCard? FanBack => Cards.Count > 2 ? Cards[2] : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults), nameof(MatchCountLabel), nameof(MatchNoun), nameof(HeaderTitle), nameof(HeaderCount), nameof(IsEmpty))]
    private int _matchCount;

    public string MatchCountLabel => MatchCount.ToString();

    [ObservableProperty]
    private string _totalLabel = string.Empty;

    private SmartListTargetKind ActiveKind => _workingList?.TargetKind ?? SmartListTargetKind.Issue;

    public string MatchNoun => $"{CountNounFor(ActiveKind, MatchCount)} match";

    public bool HasResults => Cards.Count > 0;

    public bool IsEmpty => IsListOpen && Cards.Count == 0;

    public string HeaderTitle => Cards.Count > 0 ? "MATCHES" : "NOTHING YET";

    public string HeaderCount => $"{MatchCount} {CountNounFor(ActiveKind, MatchCount)}";

    [ObservableProperty]
    private string _emptyHint = string.Empty;

    [ObservableProperty]
    private bool _canDropBlockingRule;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortLabel))]
    private string _sort = "Series";

    public string SortLabel => $"Sort: {Sort}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WhyLabel))]
    private bool _showWhy;

    public string WhyLabel => ShowWhy ? "Hide why" : "Show why";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardHeight), nameof(CoverHeight))]
    private double _cardWidth = 132;

    public double CoverHeight => Math.Round(CardWidth * 1.5);

    public double CardHeight => CoverHeight + 52;

    [ObservableProperty]
    private bool _playEntranceAnimation;

    public event Action<SmartResultCard>? SurpriseRequested;

    private static IReadOnlyList<string> SortsFor(SmartListTargetKind kind) => kind switch
    {
        SmartListTargetKind.Series => ["Name", "Most unread", "Longest idle"],
        SmartListTargetKind.Novel => ["Title", "Progress", "Recently added"],
        _ => ["Series", "Recently added", "Year", "Rating"],
    };

    private static string DefaultSort(SmartListTargetKind kind) => SortsFor(kind)[0];

    private void ResetResultState(SmartListTargetKind kind)
    {
        ClearSelection();
        Sort = DefaultSort(kind);
        IsRenaming = false;
    }

    private void ClearResults()
    {
        Cards.Clear();
        Sentence.Clear();
        MatchCount = 0;
        NotifyResultsChanged();
    }

    private IEnumerable<SmartResultCard> SortIds(SmartListTargetKind kind, IReadOnlyCollection<int> ids, string sort)
    {
        var missing = ids.Where(id => !_cards.ContainsKey((kind, id))).ToList();
        if (missing.Count > 0)
        {
            foreach (var (id, card) in _matcher.Cards(kind, missing))
            {
                _cards[(kind, id)] = card;
            }
        }

        var cards = ids.Select(id => _cards.GetValueOrDefault((kind, id))).OfType<SmartResultCard>();
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return sort switch
        {
            "Recently added" => cards.OrderByDescending(c => c.SortDate).ThenBy(c => c.SortName, comparer).ThenBy(c => c.SortNumber),
            "Year" => cards.OrderBy(c => c.SortValue).ThenBy(c => c.SortName, comparer).ThenBy(c => c.SortNumber),
            "Rating" => cards.OrderByDescending(c => c.SortRating).ThenBy(c => c.SortName, comparer).ThenBy(c => c.SortNumber),
            "Most unread" => cards.OrderByDescending(c => c.SortValue).ThenBy(c => c.SortName, comparer),
            "Longest idle" => cards.OrderBy(c => c.SortDate).ThenBy(c => c.SortName, comparer),
            "Progress" => cards.OrderByDescending(c => c.Progress).ThenBy(c => c.SortName, comparer),
            _ => cards.OrderBy(c => c.SortName, comparer).ThenBy(c => c.SortNumber),
        };
    }

    private void RefreshResults(bool listChanged)
    {
        if (IsPluginList || _workingList is null)
        {
            return;
        }

        var kind = _workingList.TargetKind;
        var ids = _matcher.Ids(kind, _workingList.RootGroup);
        int total = _matcher.Total(kind);
        TotalLabel = $"of {total} in your library";
        ShowCards(SortIds(kind, ids, Sort).ToList(), listChanged);
        UpdateRuleCounts(RootGroup, total);
        UpdateEmptyHint(kind);
        BuildSentence();
    }

    private void ShowCards(IReadOnlyList<SmartResultCard> cards, bool listChanged)
    {
        ApplyWhy(cards);
        _selectedIds.IntersectWith(cards.Select(c => c.Id));
        foreach (var card in cards)
        {
            card.IsSelected = _selectedIds.Contains(card.Id);
            card.IsSpotlit = false;
        }

        if (listChanged)
        {
            PlayEntranceAnimation = false;
        }

        if (!Cards.SequenceEqual(cards))
        {
            Cards.Clear();
            foreach (var card in cards)
            {
                Cards.Add(card);
            }
        }

        MatchCount = cards.Count;
        if (listChanged)
        {
            PlayEntranceAnimation = true;
        }

        NotifyResultsChanged();
    }

    private void NotifyResultsChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(FanFront));
        OnPropertyChanged(nameof(FanMiddle));
        OnPropertyChanged(nameof(FanBack));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(HeaderCount));
        OnPropertyChanged(nameof(MatchNoun));
        NotifySelectionChanged();
    }

    private void ApplyWhy(IReadOnlyList<SmartResultCard> cards)
    {
        foreach (var card in cards)
        {
            card.Why = null;
        }

        if (!ShowWhy || _workingList is null || IsPluginList)
        {
            return;
        }

        var kind = _workingList.TargetKind;
        foreach (var condition in SmartListQueryBuilder.Flatten(_workingList.RootGroup))
        {
            var matched = _matcher.IdsFor(kind, condition).ToHashSet();
            string why = $"{FieldLabel(kind, condition)} {OperatorLabel(condition)} {ValueLabel(kind, condition, condition.Value)}";
            foreach (var card in cards.Where(c => c.Why is null && matched.Contains(c.Id)))
            {
                card.Why = why;
            }
        }
    }

    partial void OnShowWhyChanged(bool value) => ApplyWhy(Cards.ToList());

    partial void OnSortChanged(string value)
    {
        if (_workingList is not null && !IsPluginList && Cards.Count > 0)
        {
            ShowCards(SortIds(ActiveKind, Cards.Select(c => c.Id).ToList(), value).ToList(), listChanged: true);
        }
    }

    [RelayCommand]
    private void ToggleWhy() => ShowWhy = !ShowWhy;

    private void UpdateRuleCounts(SmartListGroupViewModel? group, int total)
    {
        if (group is null)
        {
            return;
        }

        foreach (var rule in group.Conditions)
        {
            rule.SetRuleCount(_matcher.IdsFor(ActiveKind, rule.Condition).Count, total);
        }

        foreach (var child in group.ChildGroups)
        {
            UpdateRuleCounts(child, total);
        }
    }

    private void UpdateEmptyHint(SmartListTargetKind kind)
    {
        _blockingRule = null;
        CanDropBlockingRule = false;
        EmptyHint = "Loosen a rule, or add comics to your library.";
        if (_workingList is null || MatchCount > 0)
        {
            return;
        }

        var root = _workingList.RootGroup;
        int best = 0;
        foreach (var condition in root.Conditions)
        {
            var without = new SmartListConditionGroup
            {
                Mode = root.Mode,
                Conditions = root.Conditions.Where(c => !ReferenceEquals(c, condition)).ToList(),
                ChildGroups = root.ChildGroups,
            };
            int count = _matcher.Ids(kind, without).Count;
            if (count > best)
            {
                best = count;
                _blockingRule = condition;
            }
        }

        if (_blockingRule is { } rule)
        {
            EmptyHint = $"Without “{FieldLabel(kind, rule)} {OperatorLabel(rule)} {ValueLabel(kind, rule, rule.Value)}” you would get {best}.";
            CanDropBlockingRule = !IsReadOnly;
        }
    }

    [RelayCommand]
    private void DropBlockingRule()
    {
        if (_blockingRule is { } rule && RootGroup?.Conditions.FirstOrDefault(c => ReferenceEquals(c.Condition, rule)) is { } vm)
        {
            ChangeWithUndo("Rule removed", () => vm.RemoveCommand.Execute(null));
        }
    }

    public int SelectedCount => _selectedIds.Count;

    public bool HasSelection => SelectedCount > 0;

    public bool ShowSelectionBar => HasSelection && !IsWallOpen;

    public string SelectionLabel => $"{SelectedCount} selected";

    public bool CanAddToReadingList => ActiveKind != SmartListTargetKind.Novel;

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(ShowSelectionBar));
        OnPropertyChanged(nameof(ShowDraftBar));
        OnPropertyChanged(nameof(SelectionLabel));
        OnPropertyChanged(nameof(CanAddToReadingList));
    }

    [RelayCommand]
    private void ToggleSelect(SmartResultCard? card)
    {
        if (card is null)
        {
            return;
        }

        card.IsSelected = !card.IsSelected;
        if (card.IsSelected)
        {
            _selectedIds.Add(card.Id);
        }
        else
        {
            _selectedIds.Remove(card.Id);
        }

        NotifySelectionChanged();
    }

    [RelayCommand]
    private void ClearSelection()
    {
        _selectedIds.Clear();
        foreach (var card in Cards)
        {
            card.IsSelected = false;
        }

        NotifySelectionChanged();
    }

    [RelayCommand]
    private void OpenCard(SmartResultCard? card)
    {
        if (card is null)
        {
            return;
        }

        if (HasSelection)
        {
            ToggleSelect(card);
        }
        else
        {
            ShowDetails(card);
        }
    }

    [RelayCommand]
    private void ShowDetails(SmartResultCard? card)
    {
        if (card is null)
        {
            return;
        }

        if (card.Kind == SmartListTargetKind.Novel)
        {
            _goToBook(card.Id);
        }
        else
        {
            _goToSeries(card.SeriesId);
        }
    }

    [RelayCommand]
    private void ReadCard(SmartResultCard? card)
    {
        if (card is null)
        {
            return;
        }

        if (card.Kind == SmartListTargetKind.Novel)
        {
            if (ReadBook is { } readBook)
            {
                readBook(card.Id);
                return;
            }
        }
        else if (ReadIssue is { } readIssue)
        {
            int? issueId = card.Kind == SmartListTargetKind.Issue ? card.Id : NextIssueOf(card.SeriesId);
            if (issueId is int id)
            {
                readIssue(id);
                return;
            }
        }

        ShowDetails(card);
    }

    private static int? NextIssueOf(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var issues = context.Issues.Where(i => i.SeriesId == seriesId).ToList();
        var next = issues.FirstOrDefault(i => i.IsInProgress())
            ?? issues.OrderByNumber().FirstOrDefault(i => !i.HasBeenRead())
            ?? issues.OrderByNumber().FirstOrDefault();
        return next?.Id;
    }

    [RelayCommand]
    private void ReadNext()
    {
        var next = Cards.FirstOrDefault(c => !c.IsFinished) ?? Cards.FirstOrDefault();
        if (next is null)
        {
            Notify("Nothing to read", "This list is empty.");
            return;
        }

        ReadCard(next);
    }

    [RelayCommand]
    private void Surprise()
    {
        var unread = Cards.Where(c => !c.IsFinished).ToList();
        var pool = unread.Count > 0 ? unread : Cards.ToList();
        if (pool.Count > 0)
        {
            SurpriseRequested?.Invoke(pool[Random.Shared.Next(pool.Count)]);
        }
    }

    public void AnnounceSurprise(SmartResultCard card) => Notify("Surprise", $"How about {card.Name}?");

    [RelayCommand]
    private void ReadSelection()
    {
        if (Cards.FirstOrDefault(c => c.IsSelected) is { } first)
        {
            ReadCard(first);
        }
    }

    private List<int> IssueIdsOf(IReadOnlyCollection<int> cardIds)
    {
        if (ActiveKind != SmartListTargetKind.Series)
        {
            return cardIds.ToList();
        }

        using var context = PaperbunkrDb.CreateContext();
        var wanted = cardIds.ToList();
        return context.Issues.Where(i => wanted.Contains(i.SeriesId)).ToList()
            .GroupBy(i => i.SeriesId)
            .OrderBy(g => wanted.IndexOf(g.Key))
            .SelectMany(g => g.OrderByNumber())
            .Select(i => i.Id)
            .ToList();
    }

    private List<int> TargetIds(bool everything) =>
        everything ? Cards.Select(c => c.Id).ToList() : Cards.Where(c => c.IsSelected).Select(c => c.Id).ToList();

    [RelayCommand]
    private void MarkSelectionRead() => MarkRead(TargetIds(everything: false));

    public void MarkCardRead(SmartResultCard card) => MarkRead(HasSelection ? TargetIds(everything: false) : [card.Id]);

    private void MarkRead(List<int> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        if (ActiveKind == SmartListTargetKind.Novel)
        {
            MarkBooksRead(ids);
            return;
        }

        var issueIds = IssueIdsOf(ids);
        var before = new Dictionary<int, int?>();
        var seriesIds = new HashSet<int>();
        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (int id in issueIds)
            {
                var issue = context.Issues.Find(id);
                if (issue is null)
                {
                    continue;
                }

                before[id] = issue.LastPageRead;
                IssueReadStateResolver.MarkAsRead(issue);
                seriesIds.Add(issue.SeriesId);
            }

            context.SaveChanges();
        }

        IssuesMarkedRead?.Invoke(seriesIds);
        ReloadAfterReadChange();
        OfferUndo("Marked as read", before.Count == 1 ? "Marked 1 issue as read." : $"Marked {before.Count} issues as read.", () =>
        {
            using (var context = PaperbunkrDb.CreateContext())
            {
                foreach (var (id, page) in before)
                {
                    if (context.Issues.Find(id) is { } issue)
                    {
                        issue.LastPageRead = page;
                    }
                }

                context.SaveChanges();
            }

            ReloadAfterReadChange();
        });
    }

    private void MarkBooksRead(IReadOnlyList<int> bookIds)
    {
        var before = new Dictionary<int, (bool Finished, BookReadingStatus Status)>();
        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (int id in bookIds)
            {
                if (context.Books.Find(id) is { } book)
                {
                    before[id] = (book.Finished, book.Status);
                    book.Finished = true;
                    book.Status = BookReadingStatus.Finished;
                }
            }

            context.SaveChanges();
        }

        ReloadAfterReadChange();
        OfferUndo("Marked as read", before.Count == 1 ? "Marked 1 novel as read." : $"Marked {before.Count} novels as read.", () =>
        {
            using (var context = PaperbunkrDb.CreateContext())
            {
                foreach (var (id, state) in before)
                {
                    if (context.Books.Find(id) is { } book)
                    {
                        book.Finished = state.Finished;
                        book.Status = state.Status;
                    }
                }

                context.SaveChanges();
            }

            ReloadAfterReadChange();
        });
    }

    private void ReloadAfterReadChange()
    {
        ClearSelection();
        _matcher = new SmartListMatcher();
        _cards.Clear();
        RebuildSummaries();
        RefreshResults(listChanged: false);
    }

    [RelayCommand]
    private void EditSelection()
    {
        var ids = TargetIds(everything: false);
        if (ids.Count == 0)
        {
            return;
        }

        if (ActiveKind == SmartListTargetKind.Novel)
        {
            EditBooks?.Invoke(ids);
        }
        else
        {
            EditIssues?.Invoke(IssueIdsOf(ids));
        }
    }

    public SmartMenu ReadingListMenu(bool everything)
    {
        using var context = PaperbunkrDb.CreateContext();
        var items = context.ReadingLists.OrderBy(l => l.Name).Select(l => new { l.Id, l.Name }).ToList()
            .Select(l => new SmartMenuItem(l.Name, () => AddToReadingList(l.Id, l.Name, everything)))
            .ToList();
        if (PromptForName is { } prompt)
        {
            items.Add(new SmartMenuItem("New list…", () => prompt(null, name =>
            {
                var list = new ReadingList { Name = name };
                using (var inner = PaperbunkrDb.CreateContext())
                {
                    inner.ReadingLists.Add(list);
                    inner.SaveChanges();
                }

                AddToReadingList(list.Id, list.Name, everything);
            })));
        }

        return new SmartMenu(items, "Search reading lists");
    }

    private void AddToReadingList(int listId, string name, bool everything)
    {
        var issueIds = IssueIdsOf(TargetIds(everything));
        using var context = PaperbunkrDb.CreateContext();
        var result = ReadingListManager.AddIssues(context, listId, issueIds);
        context.SaveChanges();
        string message = result.Added == 0
            ? $"All {result.Skipped} already in \"{name}\"."
            : result.Skipped == 0 ? $"Added {result.Added} to \"{name}\"." : $"Added {result.Added} to \"{name}\" ({result.Skipped} already in list).";
        Notify("Added to reading list", message);
    }

    public SmartMenu CollectionMenu(bool everything)
    {
        using var context = PaperbunkrDb.CreateContext();
        var items = context.Collections
            .Where(c => c.IssueSmartListId == null && c.SeriesSmartListId == null && c.NovelSmartListId == null)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name })
            .ToList()
            .Select(c => new SmartMenuItem(c.Name, () => AddToCollection(c.Id, c.Name, everything)))
            .ToList();
        if (PromptForName is { } prompt)
        {
            items.Add(new SmartMenuItem("New collection…", () => prompt(null, name =>
            {
                int id;
                using (var inner = PaperbunkrDb.CreateContext())
                {
                    id = CollectionService.Create(inner, name).Id;
                }

                AddToCollection(id, name, everything);
            })));
        }

        return new SmartMenu(items, "Search collections");
    }

    private void AddToCollection(int collectionId, string name, bool everything)
    {
        var ids = TargetIds(everything);
        using var context = PaperbunkrDb.CreateContext();
        switch (ActiveKind)
        {
            case SmartListTargetKind.Series:
                CollectionService.AddItems(context, collectionId, seriesIds: ids);
                break;
            case SmartListTargetKind.Novel:
                CollectionService.AddItems(context, collectionId, bookIds: ids);
                break;
            default:
                CollectionService.AddItems(context, collectionId, issueIds: ids);
                break;
        }

        context.SaveChanges();
        Notify("Added to collection", $"Added {ids.Count} to \"{name}\".");
    }

    public SmartMenu SortMenu() => new(SortsFor(ActiveKind).Select(s => new SmartMenuItem(s, () => Sort = s, isChecked: s == Sort)));

    public SmartMenu ViewMenu() => new(new[]
    {
        new SmartMenuItem("Small covers", () => CardWidth = 108, isChecked: CardWidth == 108),
        new SmartMenuItem("Medium covers", () => CardWidth = 132, isChecked: CardWidth == 132),
        new SmartMenuItem("Large covers", () => CardWidth = 176, isChecked: CardWidth == 176),
        new SmartMenuItem("Light or dark", () => ThemeToggleRequested?.Invoke(), "T"),
        new SmartMenuItem(ShowWhy ? "Hide why it matched" : "Show why it matched", () => ShowWhy = !ShowWhy),
    });

    public SmartMenu OverflowMenu(Func<SmartMenu, bool> showNext)
    {
        var items = new List<SmartMenuItem>
        {
            new("Import a ComicRack list (.cbl)", () => ImportComicRackListCommand.Execute(null)),
        };
        if (!IsWallOpen && _workingList is not null)
        {
            items.Add(new SmartMenuItem("Pin to the front of the rail", () => TogglePin(), isChecked: IsPinned));
        }

        if (!IsWallOpen && Cards.Count > 0)
        {
            if (CanAddToReadingList)
            {
                items.Add(new SmartMenuItem("Add results to a reading list…", () => showNext(ReadingListMenu(everything: true))));
            }

            items.Add(new SmartMenuItem("Add results to a collection…", () => showNext(CollectionMenu(everything: true))));
        }

        items.Add(new SmartMenuItem("Refresh counts", () => RefreshSidebar(), "F5"));
        return new SmartMenu(items);
    }
}
