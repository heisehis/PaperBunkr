using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListPageViewModel
{
    public const string DrawerLibraryTab = "Library";
    public const string DrawerArcTab = "Arc";

    private IReadingListSource? _currentArcSource;
    private string? _currentArcSourceKey;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLibraryTab))]
    [NotifyPropertyChangedFor(nameof(IsArcTab))]
    private string _drawerTab = DrawerLibraryTab;

    public bool IsLibraryTab => DrawerTab == DrawerLibraryTab;

    public bool IsArcTab => DrawerTab == DrawerArcTab;

    [ObservableProperty]
    private bool _isDrawerOpen;

    [RelayCommand]
    public void OpenDrawer(string? tab)
    {
        DrawerTab = tab == DrawerArcTab ? DrawerArcTab : DrawerLibraryTab;
        IsDrawerOpen = true;
        if (IsArcTab && !IsArcSearchOpen)
        {
            IsArcSearchOpen = true;
            ArcSearchQuery = string.Empty;
            ArcSearchResults.Clear();
            ArcSearchStatus = null;
            RefreshArcSourceStatus(SelectedArcSource);
        }
    }

    [RelayCommand]
    public void CloseDrawer()
    {
        if (!IsDrawerOpen && LinkingRow is null)
        {
            return;
        }

        IsDrawerOpen = false;
        IsArcSearchOpen = false;
        LinkingRow = null;
        SuggestedMatches.Clear();
        OnPropertyChanged(nameof(HasSuggestedMatches));
        SearchResults.Clear();
        SearchQuery = string.Empty;
        SearchSelection.Clear();
        RaiseSearchSelectionState();
    }

    [RelayCommand]
    private void ToggleAddIssues()
    {
        if (IsDrawerOpen && IsLibraryTab)
        {
            CloseDrawer();
        }
        else
        {
            OpenDrawer(DrawerLibraryTab);
        }
    }

    public ObservableCollection<IssueSearchResult> SearchResults { get; } = new();

    public TileSelectionController<IssueSearchResult> SearchSelection { get; } = new();

    public bool AnySearchSelected => SearchSelection.Count > 0;

    public string AddSelectedLabel => $"Add {SearchSelection.Count} selected";

    private void RaiseSearchSelectionState()
    {
        OnPropertyChanged(nameof(AnySearchSelected));
        OnPropertyChanged(nameof(AddSelectedLabel));
    }

    [RelayCommand]
    private void ToggleSearchSelection(IssueSearchResult? result)
    {
        if (result is null)
        {
            return;
        }

        SearchSelection.Toggle(SearchResults, result, isShiftHeld: false);
        RaiseSearchSelectionState();
    }

    [RelayCommand]
    private void ClearSearchSelection()
    {
        SearchSelection.Clear(SearchResults);
        RaiseSearchSelectionState();
    }

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    partial void OnSearchQueryChanged(string value)
    {
        SearchSelection.Clear(SearchResults);
        Search();
        RaiseSearchSelectionState();
    }

    [RelayCommand]
    private void AddSelectedIssues()
    {
        if (_activeReadingListId is not int listId || SearchSelection.Count == 0 || IsLinking)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            ReadingListManager.AddIssues(
                context,
                listId,
                SearchResults.Where(r => SearchSelection.SelectedIds.Contains(r.Id)).Select(r => r.IssueId).ToList());
            context.SaveChanges();
        }

        SearchSelection.Clear();
        SearchQuery = string.Empty;
        RaiseSearchSelectionState();
        LoadReadingList(listId);
    }

    public bool DragDropImportEnabled
    {
        get
        {
            using var context = PaperbunkrDb.CreateContext();
            return context.GetOrCreateAppSettings().EnableDragDropImport;
        }
    }

    public async Task ImportDroppedPathsAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0 || !DragDropImportEnabled || _activeReadingListId is not int listId)
        {
            return;
        }

        using var job = _activity.StartJob(ActivityJobKind.Import, "Importing dropped files");
        var result = await new DragImportService(previewReadingLists: RequestImportReview is not null).ImportAsync(paths);
        if (result.PendingReadingLists is { } pending && RequestImportReview is not null) await RequestImportReview(pending);

        int added = 0;
        if (result.IssueIds.Count > 0)
        {
            using var context = PaperbunkrDb.CreateContext();
            added = ReadingListManager.AddIssues(context, listId, result.IssueIds).Added;
            if (added > 0)
            {
                context.SaveChanges();
            }
        }

        LoadReadingList(listId);

        var parts = new List<string>();
        if (added > 0)
        {
            parts.Add($"{added} comic{(added == 1 ? "" : "s")} added");
        }

        if (result.Imported > 0)
        {
            parts.Add($"{result.Imported} newly imported");
        }

        if (result.SkippedUnsupported > 0)
        {
            parts.Add($"{result.SkippedUnsupported} skipped");
        }

        if (result.ReadingListsImported > 0)
        {
            parts.Add($"{result.ReadingListsImported} reading list{(result.ReadingListsImported == 1 ? "" : "s")} imported");
        }

        if (result.SmartListsImported > 0)
        {
            parts.Add($"{result.SmartListsImported} smart list{(result.SmartListsImported == 1 ? "" : "s")} imported");
        }

        if (result.ProfilesImported > 0)
        {
            parts.Add($"{result.ProfilesImported} organizer profile{(result.ProfilesImported == 1 ? "" : "s")} imported");
        }

        CeImportAlerts.RaiseIfAny(_activity, result.ImportNotes, string.Empty);
        job.Succeed(parts.Count > 0 ? string.Join(", ", parts) + "." : "Nothing to import.");
    }

    [RelayCommand]
    private void AddAllOfSeries(IssueSearchResult? result)
    {
        if (result is null || _activeReadingListId is not int listId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            var seriesIssues = context.Issues.Where(i => i.SeriesId == result.SeriesId && !i.IsPlaceholder).AsEnumerable().OrderByNumber();
            ReadingListManager.AddIssues(context, listId, seriesIssues.Select(i => i.Id).ToList());
            context.SaveChanges();
        }

        LoadReadingList(listId);
    }

    [RelayCommand]
    private void Search()
    {
        SearchResults.Clear();
        if (string.IsNullOrWhiteSpace(SearchQuery))
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var matches = context.Issues
            .Include(i => i.Series)
            .Include(i => i.MetadataProposals)
            .AsEnumerable()
            .Where(i => !i.IsPlaceholder
                && ((i.Series?.Name ?? string.Empty).Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)
                    || (i.EffectiveNumber() ?? string.Empty).Contains(SearchQuery, StringComparison.OrdinalIgnoreCase)))
            .Take(20);

        foreach (var issue in matches)
        {
            SearchResults.Add(new IssueSearchResult
            {
                IssueId = issue.Id,
                SeriesId = issue.SeriesId,
                DisplayLabel = $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()}",
            });
        }
    }

    [RelayCommand]
    private void AddIssue(IssueSearchResult? result)
    {
        if (result is null || _activeReadingListId is not int listId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        if (LinkingRow is { } row)
        {
            ReadingListItemLinker.Relink(context, row.Item.Id, result.IssueId);
            LinkingRow = null;
        }
        else
        {
            ReadingListManager.AddIssues(context, listId, new[] { result.IssueId });
            context.SaveChanges();
        }

        SearchResults.Clear();
        SearchQuery = string.Empty;
        LoadReadingList(listId);
    }

    [ObservableProperty]
    private ReadingListItemRowViewModel? _linkingRow;

    partial void OnLinkingRowChanged(ReadingListItemRowViewModel? value)
    {
        OnPropertyChanged(nameof(IsLinking));
        OnPropertyChanged(nameof(AddResultButtonLabel));
        OnPropertyChanged(nameof(LinkingBannerText));
    }

    public bool IsLinking => LinkingRow is not null;

    public string AddResultButtonLabel => LinkingRow is null ? "Add" : "Link";

    public string? LinkingBannerText => LinkingRow is null ? null : $"Linking {LinkingRow.Name} #{LinkingRow.Number} — pick a result below, or Cancel";

    private void StartLink(ReadingListItemRowViewModel row)
    {
        if (RequestReview is not null)
        {
            Dispatcher.UIThread.Post(async () => await RequestReview(row.Item.Id));
            return;
        }
        LinkingRow = row;
        OpenDrawer(DrawerLibraryTab);
        SearchResults.Clear();
        SearchQuery = string.Empty;
        LoadSuggestedMatches(row);
    }

    public sealed record SuggestedMatch(int IssueId, string Label, string Reason)
    {
        public string CoverKey => Paperbunkr.App.Services.CoverFingerprint.Stem(IssueId, null, null);
    }

    public ObservableCollection<SuggestedMatch> SuggestedMatches { get; } = new();

    public bool HasSuggestedMatches => SuggestedMatches.Count > 0;

    private void LoadSuggestedMatches(ReadingListItemRowViewModel row)
    {
        SuggestedMatches.Clear();
        if (row.Item.Issue is { } issue)
        {
            using var context = PaperbunkrDb.CreateContext();
            var source = context.ReadingListItemSources.AsNoTracking().FirstOrDefault(s => s.ReadingListItemId == row.Item.Id);

            var reference = source is not null
                ? Paperbunkr.Data.ReadingLists.Matching.ReadingListResolver.ToReference(source)
                : new Paperbunkr.Data.ReadingLists.Matching.ComicReference(issue.Series?.Name ?? string.Empty, issue.Number ?? string.Empty, issue.Volume, issue.Year, issue.Format);
            var match = Paperbunkr.Data.ReadingLists.Matching.MatchEngine.Match(reference, Paperbunkr.Data.ReadingLists.Matching.LibraryIndex.Load(context));
            foreach (var candidate in match.Candidates.Where(c => c.Issue.Id != issue.Id).Take(8))
            {
                var comic = candidate.Issue;
                string label = comic.Year is int year ? $"{comic.SeriesName} #{comic.Number} ({year})" : $"{comic.SeriesName} #{comic.Number}";
                SuggestedMatches.Add(new SuggestedMatch(comic.Id, label, candidate.Summary + (comic.FileIsMissing ? " · file missing" : string.Empty)));
            }
        }

        OnPropertyChanged(nameof(HasSuggestedMatches));
    }

    [RelayCommand]
    private void LinkSuggestion(SuggestedMatch? suggestion)
    {
        if (suggestion is null || LinkingRow is not { } row || _activeReadingListId is not int listId)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.ReadingListItems.Any(i => i.ReadingListId == listId && i.IssueId == suggestion.IssueId && i.Id != row.Item.Id))
            {
                StatusMessage = $"{suggestion.Label} is already in this list under another entry.";
                return;
            }

            ReadingListItemLinker.Relink(context, row.Item.Id, suggestion.IssueId);
        }

        Dispatcher.UIThread.Post(() =>
        {
            LinkingRow = null;
            SuggestedMatches.Clear();
            OnPropertyChanged(nameof(HasSuggestedMatches));
            SearchResults.Clear();
            SearchQuery = string.Empty;
            LoadReadingList(listId);
        });
    }

    [RelayCommand]
    private void CancelLink()
    {
        LinkingRow = null;
        SuggestedMatches.Clear();
        OnPropertyChanged(nameof(HasSuggestedMatches));
        SearchResults.Clear();
        SearchQuery = string.Empty;
    }


    public static ArcSourceOption[] ArcSourceOptions => ReadingListSourceRegistry.Available
        .Select(s => new ArcSourceOption(s.Key, s.DisplayName, s.RequiresCredentials, s.HasBrowsableCatalog))
        .ToArray();

    public ObservableCollection<ArcSearchResultRow> ArcSearchResults { get; } = new();

    [ObservableProperty]
    private bool _isArcSearchOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedArcSourceText))]
    private ArcSourceOption _selectedArcSource = ArcSourceOptions[0];

    public string[] ArcSourceNames { get; } = ArcSourceOptions.Select(o => o.DisplayName).ToArray();

    public string SelectedArcSourceText
    {
        get => SelectedArcSource.DisplayName;
        set
        {
            var match = ArcSourceOptions.FirstOrDefault(o => o.DisplayName == value);
            if (match is not null)
            {
                SelectedArcSource = match;
            }
        }
    }

    [ObservableProperty]
    private string _arcSearchQuery = string.Empty;

    [ObservableProperty]
    private string? _arcSearchStatus;

    partial void OnSelectedArcSourceChanged(ArcSourceOption value)
    {
        _currentArcSource = null;
        _currentArcSourceKey = null;
        ArcSearchResults.Clear();
        ArcSearchQuery = string.Empty;
        RefreshArcSourceStatus(value);
    }

    [RelayCommand]
    private void ToggleArcSearch()
    {
        IsArcSearchOpen = !IsArcSearchOpen;
        IsDrawerOpen = IsArcSearchOpen;
        DrawerTab = IsArcSearchOpen ? DrawerArcTab : DrawerLibraryTab;
        ArcSearchQuery = string.Empty;
        ArcSearchResults.Clear();
        ArcSearchStatus = null;

        if (IsArcSearchOpen)
        {
            RefreshArcSourceStatus(SelectedArcSource);
        }
    }

    private void RefreshArcSourceStatus(ArcSourceOption source)
    {
        if (source.HasBrowsableCatalog)
        {
            _ = BrowseSourceCatalogAsync();
        }
        else
        {
            ArcSearchStatus = $"{source.DisplayName} is a live search - type a story arc or event name above.";
        }
    }

    private async Task BrowseSourceCatalogAsync()
    {
        var source = ResolveCurrentArcSource();
        if (source is null)
        {
            return;
        }

        ArcSearchResults.Clear();
        ArcSearchStatus = "Loading catalog…";
        try
        {
            var results = await source.SearchAsync(string.Empty, CancellationToken.None);
            foreach (var result in results.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
            {
                ArcSearchResults.Add(new ArcSearchResultRow(result));
            }

            ArcSearchStatus = results.Count == 0
                ? $"{source.DisplayName} has no titles available right now."
                : $"{results.Count} title(s) available from {source.DisplayName} - browse below or narrow with a search.";
        }
        catch (ReadingListSourceException ex)
        {
            ArcSearchStatus = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SearchArc()
    {
        if (string.IsNullOrWhiteSpace(ArcSearchQuery))
        {
            return;
        }

        var source = ResolveCurrentArcSource();
        if (source is null)
        {
            return;
        }

        ArcSearchResults.Clear();
        ArcSearchStatus = "Searching…";
        try
        {
            var results = await source.SearchAsync(ArcSearchQuery, CancellationToken.None);
            if (results.Count == 0)
            {
                ArcSearchStatus = "No story arcs found.";
                return;
            }

            foreach (var result in results)
            {
                ArcSearchResults.Add(new ArcSearchResultRow(result));
            }
            ArcSearchStatus = null;
        }
        catch (ReadingListSourceException ex)
        {
            ArcSearchStatus = ex.Message;
        }
    }

    [RelayCommand]
    private async Task UseArc(ArcSearchResultRow? row)
    {
        if (row is null)
        {
            return;
        }

        var source = ResolveCurrentArcSource();
        if (source is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        try
        {
            if (RequestImportReview is not null)
            {
                var prepared = await ArcReadingListBuilder.PrepareAsync(source, row.Result, CancellationToken.None);
                await RequestImportReview(new PreparedImport(new[] { prepared }, Array.Empty<string>()));
                return;
            }
            var created = await ArcReadingListBuilder.CreateFromArcWithReportAsync(context, source, row.Result, CancellationToken.None);
            var list = created.List;
            PlaceInThisFolder(list.Id);
            ArcSearchResults.Clear();
            ArcSearchQuery = string.Empty;
            CloseDrawer();
            _openList(list.Id);
            StatusMessage = $"Built '{list.Name}': {created.Report.Summary}"
                + (created.Report.Details() is { } details ? Environment.NewLine + details : string.Empty);
        }
        catch (Exception ex) when (ex is ReadingListSourceException or InvalidOperationException)
        {
            ArcSearchStatus = ex.Message;
        }
    }


    private IReadingListSource? ResolveCurrentArcSource()
    {
        if (_currentArcSource is not null && _currentArcSourceKey == SelectedArcSource.Key)
        {
            return _currentArcSource;
        }

        using var context = PaperbunkrDb.CreateContext();
        var source = ReadingListSourceRegistry.Get(context, SelectedArcSource.Key);
        if (source is null)
        {
            ArcSearchStatus = $"{SelectedArcSource.DisplayName} needs credentials - set them in Preferences → Advanced → Reading List Sources.";
            return null;
        }

        _currentArcSource = source;
        _currentArcSourceKey = SelectedArcSource.Key;
        return source;
    }
}
