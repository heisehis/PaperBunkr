using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public partial class BooksScreenViewModel : ViewModelBase, IContextMenuProvider, IListLayoutHost
{
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new BooksContextMenuBuilder(this).Build(target);

    private readonly Action<int> _goBookDetail;
    private readonly Action<int> _goBookSeriesDetail;
    private readonly Action<int> _goEditBook;
    private readonly Action<IReadOnlyList<int>> _goBulkEdit;
    private readonly Action<int> _goEditSeries;
    private readonly Action _goLibrarySettings;
    private readonly Action<string, string> _showToast;
    private PreferencesScreenViewModel? _preferencesForScan;

    public bool IsBookFolderOperationRunning => _preferencesForScan?.IsAnyBookFolderOperationRunning ?? false;

    public void AttachManualScan(PreferencesScreenViewModel preferences)
    {
        if (_preferencesForScan is not null)
        {
            _preferencesForScan.PropertyChanged -= OnPreferencesScanStateChanged;
        }

        _preferencesForScan = preferences;
        _preferencesForScan.PropertyChanged += OnPreferencesScanStateChanged;
        OnPropertyChanged(nameof(IsBookFolderOperationRunning));
    }

    private void OnPreferencesScanStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PreferencesScreenViewModel.IsAnyBookFolderOperationRunning)
            or nameof(PreferencesScreenViewModel.IsScanningBooks)
            or nameof(PreferencesScreenViewModel.IsClearingBookCoverCache))
        {
            OnPropertyChanged(nameof(IsBookFolderOperationRunning));
        }
    }

    [RelayCommand]
    private async Task ScanBooks()
    {
        if (_preferencesForScan is null || IsBookFolderOperationRunning)
        {
            return;
        }

        await _preferencesForScan.ScanBookFoldersFromToolbarAsync(LoadFromDatabase);
    }

    private readonly List<BookCardSample> _allCards = new();

    private bool _shiftHeld;

    public BooksScreenViewModel(Action<int> goBookDetail, Action<int> goBookSeriesDetail, Action<int> goEditBook,
        Action<IReadOnlyList<int>> goBulkEdit, Action<int> goEditSeries, Action goLibrarySettings,
        Action<string, string>? showToast = null,
        Action<string?, Action<string>>? promptForName = null,
        WorkspaceService? workspaceService = null,
        ListLayoutService? listLayoutService = null)
    {
        _goBookDetail = goBookDetail;
        _goBookSeriesDetail = goBookSeriesDetail;
        _goEditBook = goEditBook;
        _goBulkEdit = goBulkEdit;
        _goEditSeries = goEditSeries;
        _goLibrarySettings = goLibrarySettings;
        _showToast = showToast ?? ((_, _) => { });
        _promptForName = promptForName ?? ((_, _) => { });
        _workspaceService = workspaceService ?? new WorkspaceService();
        Workspaces = new ObservableCollection<WorkspaceRow>();
        Books = new ObservableCollection<BookCardSample>();
        Groups = new ObservableCollection<BookCardGroup>();
        Collections = new ObservableCollection<CollectionSummary>();

        LoadBooksSettings();
        InitializeListLayouts(listLayoutService);
        LoadFromDatabase();
        RefreshWorkspaces();
    }

    public ListLayoutsViewModel ListLayouts { get; private set; } = null!;

    WorkspaceScreen IListLayoutHost.LayoutScreen => WorkspaceScreen.Books;

    string IListLayoutHost.LayoutSelectionKey => "all";

    string IListLayoutHost.CaptureLayoutJson() => WorkspaceStateJson.Serialize(CaptureBooksState());

    void IListLayoutHost.ApplyLayoutJson(string json)
    {
        SetBooksLayoutFields(WorkspaceStateJson.DeserializeBooks(json));
        SaveBooksSettings();
        Rebuild();
        RaiseBooksLayoutBindings();
    }

    private void InitializeListLayouts(ListLayoutService? service)
    {
        ListLayouts = new ListLayoutsViewModel(this, service, _promptForName)
        {
            CloseMenu = () => ActiveDropdown = null,
        };

        if (ListLayouts.Initialize() is { } json)
        {
            SetBooksLayoutFields(WorkspaceStateJson.DeserializeBooks(json));
        }

        ListLayouts.MarkApplied();
    }

    private void SetBooksLayoutFields(BooksWorkspaceState s)
    {
#pragma warning disable MVVMTK0034
        _sortField = s.SortField;
        _sortDirection = s.SortDirection;
        _groupField = s.GroupField;
#pragma warning restore MVVMTK0034
    }

    private void RaiseBooksLayoutBindings()
    {
        foreach (var name in new[]
        {
            nameof(SortField), nameof(SortDirection), nameof(GroupField),
            nameof(SortLabel), nameof(GroupLabel), nameof(SortDirectionGlyph), nameof(IsGrouped),
        })
        {
            OnPropertyChanged(name);
        }
    }

    public ListOptionsViewModel CreateListOptions(Action close) =>
        ListOptionsViewModel.ForBooks(CaptureBooksState(), state => ListLayouts.ApplyToCurrentList(WorkspaceStateJson.Serialize(state)), close);

    public TileSelectionController<BookCardSample> Selection { get; } = new();

    public bool HasSelection => Selection.Count > 0;
    public int SelectionCount => Selection.Count;
    public string SelectionCountLabel => $"{Selection.Count} selected";

    private IList<BookCardSample> OrderedCards =>
        IsGrouped ? Groups.SelectMany(g => g.Items).ToList() : Books;

    public void SetShiftHeld(bool held) => _shiftHeld = held;

    public void ToggleBookSelection(BookCardSample card, bool isShiftHeld)
    {
        Selection.Toggle(OrderedCards, card, isShiftHeld);
        RaiseSelectionChanged();
    }

    [RelayCommand]
    private void ToggleBookSelectionCheckbox(BookCardSample? card)
    {
        if (card is not null)
        {
            ToggleBookSelection(card, isShiftHeld: false);
        }
    }

    private void RaiseSelectionChanged()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionCount));
        OnPropertyChanged(nameof(SelectionCountLabel));
    }

    [RelayCommand]
    private void SelectAllVisible()
    {
        Selection.SelectAll(OrderedCards);
        RaiseSelectionChanged();
    }

    [RelayCommand]
    private void ClearSelection()
    {
        Selection.Clear(_allCards);
        RaiseSelectionChanged();
    }

    [RelayCommand]
    private void EditSelection()
    {
        var ids = Selection.SelectedIds.ToList();
        if (ids.Count > 0)
        {
            _goBulkEdit(ids);
        }
    }

    private bool _isConfirmingDelete;

    [RelayCommand]
    private async Task DeleteSelection()
    {
        var ids = Selection.SelectedIds.ToList();
        if (ids.Count == 0 || Dialogs is null || _isConfirmingDelete)
        {
            return;
        }

        _isConfirmingDelete = true;
        try
        {
            string title = ids.Count == 1 ? "Delete book" : "Delete books";
            if (!await DeleteConfirmation.AskAsync(Dialogs, title, DeleteConfirmation.Count(ids.Count, "book"), ids.Count))
            {
                return;
            }

            Selection.Clear();
            RaiseSelectionChanged();
            DeleteBooks(ids);
        }
        finally
        {
            _isConfirmingDelete = false;
        }
    }

    public ObservableCollection<BookCardSample> Books { get; }

    public ObservableCollection<BookCardGroup> Groups { get; }

    public ObservableCollection<CollectionSummary> Collections { get; }

    public bool IsGrouped => GroupField != BooksGroupField.None;

    public bool HasBooks => Books.Count > 0 || Groups.Count > 0;

    public bool ShowEmptyLibrary => _allCards.Count == 0;

    public bool ShowNoMatches => _allCards.Count > 0 && !HasBooks;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    partial void OnSearchQueryChanged(string value)
    {
        OnPropertyChanged(nameof(HasSearch));
        OnPropertyChanged(nameof(NoMatchesMessage));
        Rebuild();
    }

    public bool HasSearch => !string.IsNullOrWhiteSpace(SearchQuery);

    public string NoMatchesMessage => HasSearch ? $"No books match “{SearchQuery.Trim()}”." : EmptyTabMessage;

    [ObservableProperty]
    private BooksSortField _sortField = BooksSortField.Title;

    partial void OnSortFieldChanged(BooksSortField value)
    {
        OnPropertyChanged(nameof(SortLabel));
        SaveBooksSettings();
        Rebuild();
    }

    [ObservableProperty]
    private SortDirection _sortDirection = SortDirection.Ascending;

    partial void OnSortDirectionChanged(SortDirection value)
    {
        OnPropertyChanged(nameof(SortDirectionGlyph));
        SaveBooksSettings();
        Rebuild();
    }

    [ObservableProperty]
    private BooksGroupField _groupField = BooksGroupField.None;

    partial void OnGroupFieldChanged(BooksGroupField value)
    {
        OnPropertyChanged(nameof(IsGrouped));
        OnPropertyChanged(nameof(GroupLabel));
        RaiseLayoutFlags();
        SaveBooksSettings();
        Rebuild();
    }

    public string SortLabel => SortField switch
    {
        BooksSortField.Author => "Author",
        BooksSortField.RecentlyAdded => "Recently added",
        BooksSortField.LastOpened => "Last opened",
        BooksSortField.Rating => "Rating",
        BooksSortField.Progress => "Progress",
        BooksSortField.Publisher => "Publisher",
        BooksSortField.Published => "Published",
        BooksSortField.SeriesOrder => "Series order",
        _ => "Title",
    };

    public string SortDirectionGlyph => SortDirection == SortDirection.Ascending ? "↑" : "↓";

    public string GroupLabel => GroupField switch
    {
        BooksGroupField.Series => "Series",
        BooksGroupField.Author => "Author",
        BooksGroupField.Status => "Status",
        BooksGroupField.Publisher => "Publisher",
        BooksGroupField.Language => "Language",
        BooksGroupField.Genre => "Genre",
        _ => "None",
    };

    public ObservableCollection<BooksStatusTabItem> StatusTabs { get; } = new(new[]
    {
        new BooksStatusTabItem(BooksStatusTab.All, "All"),
        new BooksStatusTabItem(BooksStatusTab.Reading, "Reading"),
        new BooksStatusTabItem(BooksStatusTab.WantToRead, "Want to read"),
        new BooksStatusTabItem(BooksStatusTab.Unread, "Unread"),
        new BooksStatusTabItem(BooksStatusTab.Finished, "Finished"),
        new BooksStatusTabItem(BooksStatusTab.Abandoned, "Abandoned"),
    });

    [ObservableProperty]
    private BooksStatusTab _activeStatusTab = BooksStatusTab.All;

    partial void OnActiveStatusTabChanged(BooksStatusTab value)
    {
        OnPropertyChanged(nameof(EmptyTabMessage));
        OnPropertyChanged(nameof(NoMatchesMessage));
        SaveBrowseViewSettings();
        Rebuild();
    }

    [RelayCommand]
    private void SetStatusTab(BooksStatusTab tab) => ActiveStatusTab = tab;

    private void RefreshStatusTabs()
    {
        var counts = BooksBrowseQuery.TabCounts(_allCards);
        foreach (var item in StatusTabs)
        {
            item.Count = counts.GetValueOrDefault(item.Tab);
            item.IsActive = item.Tab == ActiveStatusTab;
        }
    }

    public string EmptyTabMessage => ActiveStatusTab switch
    {
        BooksStatusTab.All => "No books match your search or filters.",
        BooksStatusTab.Reading => "Nothing is marked as Reading right now.",
        BooksStatusTab.WantToRead => "No books on your Want to read list.",
        BooksStatusTab.Unread => "No unread books match.",
        BooksStatusTab.Finished => "No finished books match.",
        _ => "No abandoned books match.",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAuthorFilter), nameof(AuthorFilterLabel))]
    private string? _authorFilter;

    public bool HasAuthorFilter => !string.IsNullOrWhiteSpace(AuthorFilter);

    public string AuthorFilterLabel => $"Author: {AuthorFilter}";

    partial void OnAuthorFilterChanged(string? value) => Rebuild();

    [ObservableProperty]
    private string _authorSummary = string.Empty;

    [ObservableProperty]
    private double _authorFinishedFraction;

    private void RefreshAuthorSummary()
    {
        if (string.IsNullOrWhiteSpace(AuthorFilter))
        {
            AuthorSummary = string.Empty;
            AuthorFinishedFraction = 0;
            return;
        }

        var mine = _allCards.Where(c => !c.IsGhost && string.Equals(c.Author?.Trim(), AuthorFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        int finished = mine.Count(c => c.Status == BookReadingStatus.Finished);
        AuthorSummary = $"{mine.Count} book{(mine.Count == 1 ? string.Empty : "s")} · {finished} finished";
        AuthorFinishedFraction = mine.Count == 0 ? 0 : (double)finished / mine.Count;
    }

    [RelayCommand]
    private void ClearAuthorFilter() => AuthorFilter = null;

    private IReadOnlySet<int>? _shelfIds;

    internal BookShelfService ShelfService { get; set; } = new();

    public ObservableCollection<BookShelfRow> BuiltInShelves { get; } = new();

    public ObservableCollection<BookShelfRow> SmartShelves { get; } = new();

    public ObservableCollection<BookShelfRow> CollectionShelves { get; } = new();

    public bool HasSmartShelves => SmartShelves.Count > 0;

    public bool HasCollectionShelves => CollectionShelves.Count > 0;

    private BookShelf? _activeShelf;

    public bool HasActiveShelf => _activeShelf is not null;

    public string ShelfButtonLabel => _activeShelf is null ? "Shelves" : $"Shelf: {_activeShelf.Name}";

    public bool IsShelvesOpen => ActiveDropdown == "shelves";

    public bool IsAddMenuOpen => ActiveDropdown == "add";

    public Action? GoCalibreImport { get; set; }

    public Action? GoCatalogs { get; set; }

    [RelayCommand]
    private void BrowseCatalogs()
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ActiveDropdown = null);
        GoCatalogs?.Invoke();
    }

    [RelayCommand]
    private void ToggleAddMenu() => ActiveDropdown = ActiveDropdown == "add" ? null : "add";

    [RelayCommand]
    private void ImportFromCalibre()
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ActiveDropdown = null);
        GoCalibreImport?.Invoke();
    }

    [RelayCommand]
    private void ToggleShelves()
    {
        if (ActiveDropdown != "shelves")
        {
            RefreshShelves();
        }

        ActiveDropdown = ActiveDropdown == "shelves" ? null : "shelves";
    }

    private void RefreshShelves()
    {
        BuiltInShelves.Clear();
        SmartShelves.Clear();
        CollectionShelves.Clear();

        var shelves = ShelfService.List();
        foreach (var shelf in shelves)
        {
            var members = ShelfService.Resolve(shelf);
            var cards = _allCards.Where(c => !c.IsGhost && members.Contains(c.BookId)).ToList();
            var row = new BookShelfRow(shelf)
            {
                IsActive = _activeShelf?.Key == shelf.Key,
                Count = cards.Count,
                Fan = cards.Take(3).ToList(),
            };
            (shelf.Kind switch
            {
                BookShelfKind.SmartList => SmartShelves,
                BookShelfKind.Collection => CollectionShelves,
                _ => BuiltInShelves,
            }).Add(row);
        }

        if (_activeShelf is not null && shelves.All(s => s.Key != _activeShelf.Key))
        {
            SetShelf(null);
        }

        OnPropertyChanged(nameof(HasSmartShelves));
        OnPropertyChanged(nameof(HasCollectionShelves));
    }

    [RelayCommand]
    private void SelectShelf(BookShelfRow? row)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ActiveDropdown = null);
        SetShelf(row?.Shelf.Key == _activeShelf?.Key ? null : row?.Shelf);
    }

    [RelayCommand]
    private void ClearShelf() => SetShelf(null);

    private void SetShelf(BookShelf? shelf)
    {
        _activeShelf = shelf;
        _shelfIds = shelf is null ? null : ShelfService.Resolve(shelf);

        foreach (var row in BuiltInShelves.Concat(SmartShelves).Concat(CollectionShelves))
        {
            row.IsActive = shelf is not null && row.Shelf.Key == shelf.Key;
        }

        OnPropertyChanged(nameof(HasActiveShelf));
        OnPropertyChanged(nameof(ShelfButtonLabel));
        Rebuild();
    }

    [ObservableProperty]
    private BooksViewMode _viewMode = BooksViewMode.Grid;

    partial void OnViewModeChanged(BooksViewMode value)
    {
        OnPropertyChanged(nameof(IsBookshelfView));
        OnPropertyChanged(nameof(IsGridView));
        RaiseLayoutFlags();
        RefreshAlphabetIndex();
        SaveBrowseViewSettings();
    }

    public bool IsBookshelfView => ViewMode == BooksViewMode.Bookshelf;

    public bool IsGridUngrouped => IsGridView && !IsGrouped;
    public bool IsGridGrouped => IsGridView && IsGrouped;
    public bool IsShelfUngrouped => IsBookshelfView && !IsGrouped;
    public bool IsShelfGrouped => IsBookshelfView && IsGrouped;

    [ObservableProperty]
    private IReadOnlyList<AlphabetIndexEntry> _alphabetIndex = System.Array.Empty<AlphabetIndexEntry>();

    [ObservableProperty]
    private bool _showAlphabetIndex;

    private void RefreshAlphabetIndex()
    {
        ShowAlphabetIndex = HasBooks && BooksAlphabet.Applies(IsGrouped, GroupField, SortField);
        AlphabetIndex = ShowAlphabetIndex ? BooksAlphabet.Build(Books, Groups, IsGrouped, SortField) : System.Array.Empty<AlphabetIndexEntry>();
    }

    private void RaiseLayoutFlags()
    {
        OnPropertyChanged(nameof(IsGridUngrouped));
        OnPropertyChanged(nameof(IsGridGrouped));
        OnPropertyChanged(nameof(IsShelfUngrouped));
        OnPropertyChanged(nameof(IsShelfGrouped));
    }

    public bool IsGridView => ViewMode == BooksViewMode.Grid;

    [RelayCommand]
    private void SetViewMode(BooksViewMode mode) => ViewMode = mode;

    private void SaveBrowseViewSettings()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.BooksActiveStatusTab = ActiveStatusTab;
        settings.BooksViewMode = ViewMode;
        context.SaveChanges();
    }

    [ObservableProperty]
    private string? _activeDropdown;

    public bool IsSortOpen => ActiveDropdown == "sort";
    public bool IsGroupOpen => ActiveDropdown == "group";

    partial void OnActiveDropdownChanged(string? value)
    {
        OnPropertyChanged(nameof(IsSortOpen));
        OnPropertyChanged(nameof(IsGroupOpen));
        OnPropertyChanged(nameof(IsShelvesOpen));
        OnPropertyChanged(nameof(IsAddMenuOpen));
        OnPropertyChanged(nameof(IsWorkspaceOpen));
        OnPropertyChanged(nameof(IsSelectionStatusOpen));
        OnPropertyChanged(nameof(IsSelectionRateOpen));
    }

    [RelayCommand] private void ToggleSort() => ActiveDropdown = ActiveDropdown == "sort" ? null : "sort";
    [RelayCommand] private void ToggleGroup() => ActiveDropdown = ActiveDropdown == "group" ? null : "group";
    [RelayCommand] private void SetSortField(BooksSortField field) => SortField = field;
    [RelayCommand] private void SetGroupField(BooksGroupField field) => GroupField = field;
    [RelayCommand] private void ToggleSortDirection() =>
        SortDirection = SortDirection == SortDirection.Ascending ? SortDirection.Descending : SortDirection.Ascending;
    [RelayCommand] private void ClearSearch() => SearchQuery = string.Empty;

    private readonly WorkspaceService _workspaceService;
    private readonly Action<string?, Action<string>> _promptForName;
    private int? _activeWorkspaceId;
    private bool _suppressWorkspaceTracking;

    public ObservableCollection<WorkspaceRow> Workspaces { get; }

    public bool IsWorkspaceOpen => ActiveDropdown == "workspace";

    public string ActiveWorkspaceLabel =>
        Workspaces.FirstOrDefault(w => w.Id == _activeWorkspaceId)?.Name ?? "Workspace";

    public bool HasReorderableWorkspaces => Workspaces.Count(w => !w.IsBuiltIn) > 1;

    [RelayCommand] private void ToggleWorkspace() => ActiveDropdown = ActiveDropdown == "workspace" ? null : "workspace";

    private void RefreshWorkspaces()
    {
        Workspaces.Clear();
        foreach (var w in _workspaceService.List(WorkspaceScreen.Books))
        {
            Workspaces.Add(new WorkspaceRow(w.Id, w.Name, w.IsBuiltIn, w.Id == _activeWorkspaceId));
        }

        OnPropertyChanged(nameof(ActiveWorkspaceLabel));
        OnPropertyChanged(nameof(HasReorderableWorkspaces));
    }

    private BooksWorkspaceState CaptureBooksState() => new(SortField, SortDirection, GroupField);

    [RelayCommand]
    private void ApplyWorkspace(int id)
    {
        var row = _workspaceService.List(WorkspaceScreen.Books).FirstOrDefault(w => w.Id == id);
        if (row is null)
        {
            RefreshWorkspaces();
            return;
        }

        var s = WorkspaceStateJson.DeserializeBooks(row.StateJson);
        _suppressWorkspaceTracking = true;
        try
        {
#pragma warning disable MVVMTK0034
            _sortField = s.SortField;
            _sortDirection = s.SortDirection;
            _groupField = s.GroupField;
#pragma warning restore MVVMTK0034
            _activeWorkspaceId = id;
            SaveBooksSettings();
            Rebuild();

            foreach (var name in new[]
            {
                nameof(SortField), nameof(SortDirection), nameof(GroupField),
                nameof(SortLabel), nameof(GroupLabel), nameof(SortDirectionGlyph), nameof(IsGrouped),
                nameof(ActiveWorkspaceLabel),
            })
            {
                OnPropertyChanged(name);
            }
        }
        finally
        {
            _suppressWorkspaceTracking = false;
        }

        RefreshWorkspaces();

        Dispatcher.UIThread.Post(() => ActiveDropdown = null);
    }

    [RelayCommand]
    private void SaveWorkspaceAs() => _promptForName(null, name =>
    {
        string json = WorkspaceStateJson.Serialize(CaptureBooksState());
        var existing = _workspaceService.List(WorkspaceScreen.Books)
            .FirstOrDefault(w => !w.IsBuiltIn && string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

        int id;
        if (existing is not null)
        {
            _workspaceService.UpdateState(existing.Id, json);
            id = existing.Id;
        }
        else
        {
            id = _workspaceService.Create(WorkspaceScreen.Books, name, json).Id;
        }

        _activeWorkspaceId = id;
        RefreshWorkspaces();
        PersistActiveWorkspaceId();
    });

    [RelayCommand]
    private void RenameWorkspace(int id)
    {
        var row = Workspaces.FirstOrDefault(w => w.Id == id);
        if (row is null || row.IsBuiltIn)
        {
            return;
        }

        _promptForName(row.Name, name =>
        {
            _workspaceService.Rename(id, name);
            RefreshWorkspaces();
        });
    }

    [RelayCommand]
    private void DeleteWorkspace(int id)
    {
        var row = Workspaces.FirstOrDefault(w => w.Id == id);
        if (row is null || row.IsBuiltIn)
        {
            return;
        }

        _workspaceService.Delete(id);
        if (_activeWorkspaceId == id)
        {
            _activeWorkspaceId = null;
            PersistActiveWorkspaceId();
        }

        Dispatcher.UIThread.Post(RefreshWorkspaces);
    }

    [RelayCommand] private void MoveWorkspaceUp(int id) => MoveWorkspace(id, -1);
    [RelayCommand] private void MoveWorkspaceDown(int id) => MoveWorkspace(id, +1);

    private void MoveWorkspace(int id, int delta)
    {
        var user = Workspaces.Where(w => !w.IsBuiltIn).Select(w => w.Id).ToList();
        int index = user.IndexOf(id);
        int target = index + delta;
        if (index < 0 || target < 0 || target >= user.Count)
        {
            return;
        }

        (user[index], user[target]) = (user[target], user[index]);
        _workspaceService.Reorder(WorkspaceScreen.Books, user);

        Dispatcher.UIThread.Post(RefreshWorkspaces);
    }

    [RelayCommand]
    private void ResetToDefaultView()
    {
        var allBooks = _workspaceService.List(WorkspaceScreen.Books).FirstOrDefault(w => w.IsBuiltIn && w.Name == "All books");
        if (allBooks is not null)
        {
            ApplyWorkspace(allBooks.Id);
        }
    }

    private void PersistActiveWorkspaceId()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.BooksActiveWorkspaceId = _activeWorkspaceId;
        context.SaveChanges();
    }

    public void LoadFromDatabase()
    {
        using var context = PaperbunkrDb.CreateContext();

        var books = context.Books
            .Include(b => b.BookSeries)
            .Include(b => b.Tags)
            .ToList();

        var readingIds = books.Where(b => b.Status == BookReadingStatus.Reading).Select(b => b.Id).ToHashSet();
        var sessionsByBook = readingIds.Count == 0
            ? new Dictionary<int, List<ReadingEvent>>()
            : context.ReadingEvents.AsNoTracking()
                .Where(e => e.ItemType == ReadingItemType.Novel && readingIds.Contains(e.ItemId))
                .ToList()
                .GroupBy(e => e.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());

        _allCards.Clear();
        _allCards.AddRange(books.Select(b => BookCardSample.FromBook(b, sessionsByBook.TryGetValue(b.Id, out var sessions)
            ? Paperbunkr.Data.Books.BookReadingStatsResolver.Compute(sessions, b.CharacterCount, Paperbunkr.Data.Books.BookProgress.Compute(b), finished: false).TimeLeft
            : null)));

        if (PreviewBook is { } previousPreview)
        {
            PreviewBook = _allCards.FirstOrDefault(card => card.BookId == previousPreview.BookId);
        }

        Selection.Clear();
        RaiseSelectionChanged();

        if (_activeShelf is not null)
        {
            _shelfIds = ShelfService.Resolve(_activeShelf);
        }

        Collections.Clear();
        foreach (var collection in Paperbunkr.Data.Collections.CollectionOrdering.Apply(context.Collections.Include(c => c.Items)))
        {
            Collections.Add(new CollectionSummary { Id = collection.Id, Name = collection.Name, Count = collection.Items.Count, AccentColor = collection.AccentColor });
        }

        RefreshShelves();
        RefreshSpread();
        Rebuild();
    }

    [RelayCommand]
    private void AddBookToCollection((int BookId, int CollectionId) target)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = context.Collections.Find(target.CollectionId);
        if (collection is null)
        {
            return;
        }

        int before = context.CollectionItems.Count(ci => ci.CollectionId == collection.Id);
        CollectionService.AddItems(context, collection.Id, bookIds: Selection.UnionForAction(target.BookId));
        int added = context.CollectionItems.Count(ci => ci.CollectionId == collection.Id) - before;
        _showToast("Added to collection", added switch
        {
            0 => $"Already in \"{collection.Name}\".",
            1 => $"Added to \"{collection.Name}\".",
            _ => $"Added {added} to \"{collection.Name}\".",
        });
    }

    internal IDialogService? Dialogs { get; set; }

    internal Action<ToastRequest>? ShowToastRequest { get; set; }

    private CollectionRemovalFlow? _removalFlow;

    private CollectionRemovalFlow RemovalFlow => _removalFlow ??= new CollectionRemovalFlow(
        () => Dialogs,
        request =>
        {
            if (ShowToastRequest is { } show)
            {
                show(request);
            }
            else
            {
                _showToast(request.Title, request.Message ?? string.Empty);
            }
        },
        LoadFromDatabase);

    internal IReadOnlySet<int> CollectionsHoldingBooks(IReadOnlyList<int> bookIds)
    {
        if (Collections.Count == 0)
        {
            return new HashSet<int>();
        }

        using var context = PaperbunkrDb.CreateContext();
        return CollectionService.HoldingAll(context, bookIds: bookIds);
    }

    [RelayCommand]
    private Task RemoveBooksFromCollection((IReadOnlyList<int> BookIds, int CollectionId) target) =>
        RemovalFlow.RemoveAsync(new CollectionRemovalRequest(target.CollectionId, BookIds: target.BookIds), ClearSelection);

    [RelayCommand]
    private void CreateCollectionAndAddBook(int bookId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var collection = CollectionService.Create(context, "New Collection");
        CollectionService.AddItems(context, collection.Id, bookIds: Selection.UnionForAction(bookId));
        LoadFromDatabase();
    }

    private PluginHostService? _pluginHost;

    public bool HasPluginHost => _pluginHost is not null;

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
    }

    public IEnumerable<Command> NovelBooksPluginCommands => _pluginHost?.GetNovelBooksCommands() ?? Enumerable.Empty<Command>();

    [RelayCommand]
    private async Task RunNovelBooksPlugin((int BookId, Command Command) target)
    {
        if (_pluginHost is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var book = context.Books.Find(target.BookId);
        if (book is null)
        {
            return;
        }

        await _pluginHost.RunNovelBooksCommandAsync(target.Command, new[] { book });
    }

    [ObservableProperty]
    private bool _playEntranceAnimation;

    private BooksBrowseOptions BrowseOptions => new(ActiveStatusTab, SearchQuery, _shelfIds, AuthorFilter, SortField, SortDirection, GroupField);

    private void Rebuild()
    {
        PlayEntranceAnimation = false;
        PlayEntranceAnimation = true;
        OnPropertyChanged(nameof(ShowSpread));
        RaiseChromeLabels();

        var options = BrowseOptions;
        var sorted = BooksBrowseQuery.Sort(BooksBrowseQuery.Filter(_allCards, options), options.Sort, options.Direction);

        Books.Clear();
        Groups.Clear();
        if (IsGrouped)
        {
            var groups = BooksBrowseQuery.Group(sorted, GroupField, SortField);
            if (GroupField == BooksGroupField.Series && options.Tab == BooksStatusTab.All && options.ShelfIds is null
                && string.IsNullOrWhiteSpace(options.Author) && string.IsNullOrWhiteSpace(options.Search))
            {
                BooksBrowseQuery.AddGhosts(groups, _allCards, SortField, SortDirection);
            }

            foreach (var group in groups)
            {
                Groups.Add(group);
            }
        }
        else
        {
            foreach (var card in sorted)
            {
                Books.Add(card);
            }
        }

        foreach (var card in _allCards)
        {
            card.IsSelected = Selection.IsSelected(card.BookId);
        }

        RefreshStatusTabs();
        RefreshAuthorSummary();
        OnPropertyChanged(nameof(HasBooks));
        RefreshAlphabetIndex();
        OnPropertyChanged(nameof(ShowEmptyLibrary));
        OnPropertyChanged(nameof(ShowNoMatches));
    }

    private void LoadBooksSettings()
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
#pragma warning disable MVVMTK0034
        _sortField = settings.BooksSortField;
        _sortDirection = settings.BooksSortDirection;
        _groupField = settings.BooksGroupField;
        _activeWorkspaceId = settings.BooksActiveWorkspaceId;
        _activeStatusTab = settings.BooksActiveStatusTab;
        _viewMode = settings.BooksViewMode;
#pragma warning restore MVVMTK0034
    }

    private void SaveBooksSettings()
    {
        if (!_suppressWorkspaceTracking && _activeWorkspaceId is not null)
        {
            _activeWorkspaceId = null;
            OnPropertyChanged(nameof(ActiveWorkspaceLabel));
            for (int i = 0; i < Workspaces.Count; i++)
            {
                if (Workspaces[i].IsActive)
                {
                    Workspaces[i] = Workspaces[i] with { IsActive = false };
                }
            }
        }

        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.BooksActiveWorkspaceId = _activeWorkspaceId;
        settings.BooksSortField = SortField;
        settings.BooksSortDirection = SortDirection;
        settings.BooksGroupField = GroupField;
        context.SaveChanges();

        ListLayouts?.TrackChange();
    }

    [RelayCommand]
    private void CardClick(BookCardSample? book)
    {
        if (book is null || book.IsGhost)
        {
            return;
        }

        if (HasSelection)
        {
            ToggleBookSelection(book, _shiftHeld);
        }
        else
        {
            _goBookDetail(book.BookId);
        }

        _shiftHeld = false;
    }

    [RelayCommand]
    private void OpenSeries(int? bookSeriesId)
    {
        if (bookSeriesId is int id)
        {
            _goBookSeriesDetail(id);
        }
    }

    [RelayCommand]
    private void EditBook(int bookId) => _goEditBook(bookId);

    public Action<int>? GoMatchBook { get; set; }

    public Action<IReadOnlyList<int>>? RunBulkMatch { get; set; }

    [RelayCommand]
    private void MatchBook(int bookId) => GoMatchBook?.Invoke(bookId);

    [RelayCommand]
    private void MatchSelection()
    {
        var ids = Selection.SelectedIds.ToList();
        if (ids.Count > 0)
        {
            RunBulkMatch?.Invoke(ids);
        }
    }

    [RelayCommand]
    private void SetBookStatus((int BookId, BookReadingStatus Status) target)
    {
        if (new BookQuickEditService().SetStatus(new[] { target.BookId }, target.Status))
        {
            LoadFromDatabase();
        }
    }

    [RelayCommand]
    private void RateBook((int BookId, float? Rating) target)
    {
        if (new BookQuickEditService().SetRating(new[] { target.BookId }, target.Rating))
        {
            LoadFromDatabase();
        }
    }

    [RelayCommand]
    private void EditSeries(int? bookSeriesId)
    {
        if (bookSeriesId is int id)
        {
            _goEditSeries(id);
        }
    }

    [RelayCommand]
    private void OpenLibrarySettings() => _goLibrarySettings();

    [RelayCommand]
    private void DeleteBook(int bookId) => DeleteBooks(new[] { bookId });

    private void DeleteBooks(IEnumerable<int> bookIds)
    {
        var ids = bookIds.ToList();
        using var context = PaperbunkrDb.CreateContext();
        var books = context.Books.Where(b => ids.Contains(b.Id)).ToList();
        if (books.Count == 0)
        {
            return;
        }

        var affectedSeriesIds = books.Select(b => b.BookSeriesId).Where(id => id is not null).Distinct().ToList();

        foreach (var book in books)
        {
            RecycleBinHelper.SendToRecycleBin(book.FilePath);
            context.Books.Remove(book);
        }

        context.SaveChanges();

        foreach (var book in books)
        {
            BookCoverImageCache.Invalidate(book.Id);
        }

        foreach (var seriesId in affectedSeriesIds)
        {
            BookSeriesMaintenance.PruneIfEmpty(context, seriesId);
        }

        LoadFromDatabase();
    }
}
