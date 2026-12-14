using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    private bool _libraryHealthTabChosen;

    public LibraryHealthSections LibraryHealthSections { get; } = new();

    private PublisherGapsViewModel? _publisherGaps;

    public PublisherGapsViewModel PublisherGaps => _publisherGaps ??= new PublisherGapsViewModel(dialogs: _dialogService);

    private ReadingListRepairViewModel? _readingListRepair;

    public ReadingListRepairViewModel ReadingListRepair => _readingListRepair ??= new ReadingListRepairViewModel();

    private LeftoverFilesViewModel? _leftoverFiles;

    public LeftoverFilesViewModel LeftoverFiles => _leftoverFiles ??= new LeftoverFilesViewModel(_contextFactory, _activity);

    private CollectionGapsViewModel? _collectionGaps;
    private MetadataConsistencyViewModel? _metadataConsistency;
    private Action<int>? _openSeries;
    private Action<int>? _openIssueEditor;

    public CollectionGapsViewModel CollectionGaps => _collectionGaps ??= new CollectionGapsViewModel(_contextFactory) { OpenSeries = _openSeries, Dialogs = _dialogService, ShowToast = _showToast };

    public MetadataConsistencyViewModel MetadataConsistency =>
        _metadataConsistency ??= new MetadataConsistencyViewModel(_contextFactory) { OpenSeries = _openSeries, OpenIssueEditor = _openIssueEditor };

    private BookDuplicatesViewModel? _bookDuplicates;

    public BookDuplicatesViewModel BookDuplicates => _bookDuplicates ??= new BookDuplicatesViewModel(_contextFactory);

    private ChapterAlignmentViewModel? _chapterAlignment;

    public ChapterAlignmentViewModel ChapterAlignment => _chapterAlignment ??= new ChapterAlignmentViewModel(_contextFactory) { OpenSeries = _openSeries };

    public void AttachNavigation(Action<int> openSeries, Action<int> openIssueEditor)
    {
        _openSeries = openSeries;
        _openIssueEditor = openIssueEditor;
        if (_chapterAlignment is not null)
        {
            _chapterAlignment.OpenSeries = openSeries;
        }

        if (_collectionGaps is not null)
        {
            _collectionGaps.OpenSeries = openSeries;
        }

        if (_metadataConsistency is not null)
        {
            _metadataConsistency.OpenSeries = openSeries;
            _metadataConsistency.OpenIssueEditor = openIssueEditor;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLibraryHealthOverviewTab), nameof(IsLibraryHealthReviewTab), nameof(IsLibraryHealthFilesTab))]
    private LibraryHealthTab _activeLibraryHealthTab = LibraryHealthTab.Overview;

    public bool IsLibraryHealthOverviewTab => ActiveLibraryHealthTab == LibraryHealthTab.Overview;

    public bool IsLibraryHealthReviewTab => ActiveLibraryHealthTab == LibraryHealthTab.Review;

    public bool IsLibraryHealthFilesTab => ActiveLibraryHealthTab == LibraryHealthTab.Files;

    private void InitLibraryHealthTabs()
    {
        LibraryHealthSections.CollectionGaps.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryHealthSectionState.IsOpen) && LibraryHealthSections.CollectionGaps.IsOpen)
            {
                CollectionGaps.EnsureScanned();
            }
        };
        LibraryHealthSections.BookDuplicates.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryHealthSectionState.IsOpen) && LibraryHealthSections.BookDuplicates.IsOpen)
            {
                BookDuplicates.EnsureScanned();
            }
        };
        LibraryHealthSections.ChapterAlignment.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryHealthSectionState.IsOpen) && LibraryHealthSections.ChapterAlignment.IsOpen)
            {
                ChapterAlignment.EnsureScanned();
            }
        };
        LibraryHealthSections.MetadataConsistency.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryHealthSectionState.IsOpen) && LibraryHealthSections.MetadataConsistency.IsOpen)
            {
                MetadataConsistency.EnsureScanned();
            }
        };

        NeedsReview.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(NeedsReviewViewModel.HasLoaded) && !_libraryHealthTabChosen && NeedsReview.HasPendingItems)
            {
                ActiveLibraryHealthTab = LibraryHealthTab.Review;
            }
        };
    }

    private void LoadLibraryHealthTab(AppSettings settings)
    {
        if (Enum.TryParse<LibraryHealthTab>(settings.LibraryHealthTab, out var remembered) && Enum.IsDefined(remembered))
        {
            _libraryHealthTabChosen = true;
            ActiveLibraryHealthTab = remembered;
        }
    }

    private void ChooseLibraryHealthTab(LibraryHealthTab tab)
    {
        _libraryHealthTabChosen = true;
        ActiveLibraryHealthTab = tab;
        PersistBehaviorSetting(s => s.LibraryHealthTab = tab.ToString());
    }

    [RelayCommand]
    private void ShowLibraryHealthOverviewTab() => ChooseLibraryHealthTab(LibraryHealthTab.Overview);

    [RelayCommand]
    private void ShowLibraryHealthReviewTab() => ChooseLibraryHealthTab(LibraryHealthTab.Review);

    [RelayCommand]
    private void ShowLibraryHealthFilesTab() => ChooseLibraryHealthTab(LibraryHealthTab.Files);

    public void OpenLibraryHealth(LibraryHealthTab? tab = null, string? sectionKeyOrAnchor = null)
    {
        ActiveSection = PreferencesSection.Library;
        LibraryTabs.Select(LibraryTabKeys.Health);

        var section = LibraryHealthSections.Find(sectionKeyOrAnchor);
        if (section is not null)
        {
            _libraryHealthTabChosen = true;
            ActiveLibraryHealthTab = section.Tab;
            section.IsOpen = true;
            SyncHealthSelection(section);
        }
        else if (tab is { } explicitTab)
        {
            _libraryHealthTabChosen = true;
            ActiveLibraryHealthTab = explicitTab;
        }

        ScrollToAnchorRequested?.Invoke(section?.Anchor ?? "library.health");
    }

    private void RevealLibraryHealthAnchor(string anchorKey)
    {
        var section = LibraryHealthSections.Find(anchorKey);
        if (section is null)
        {
            return;
        }

        _libraryHealthTabChosen = true;
        LibraryTabs.Select(LibraryTabKeys.Health);
        ActiveLibraryHealthTab = section.Tab;
        section.IsOpen = true;
        SyncHealthSelection(section);
    }

    [RelayCommand]
    private void ReviewLibraryHealthSection(LibraryHealthSectionState? section)
    {
        if (section is null)
        {
            return;
        }

        ChooseLibraryHealthTab(section.Tab);
        section.IsOpen = true;
        SyncHealthSelection(section);
    }
}
