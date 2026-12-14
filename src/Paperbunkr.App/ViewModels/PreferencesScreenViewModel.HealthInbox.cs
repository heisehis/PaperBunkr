using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed partial class HealthCategoryRow : ObservableObject
{
    public HealthCategoryRow(LibraryHealthSectionState? section, string title)
    {
        Section = section;
        Title = title;
    }

    public LibraryHealthSectionState? Section { get; }

    public string Title { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCount))]
    private string _countText = string.Empty;

    public bool HasCount => !string.IsNullOrEmpty(CountText) && CountText != "0";

    [ObservableProperty]
    private bool _isSelected;
}

public partial class PreferencesScreenViewModel
{
    public static class LibraryTabKeys
    {
        public const string Folders = "folders";
        public const string Health = "health";
        public const string Scanning = "scanning";
        public const string Tags = "tags";
    }

    public SettingsTabs LibraryTabs { get; } = new(new SettingsTabItem[]
    {
        new(LibraryTabKeys.Folders, "Folders"),
        new(LibraryTabKeys.Health, "Health"),
        new(LibraryTabKeys.Scanning, "Scanning"),
        new(LibraryTabKeys.Tags, "Virtual tags"),
    });

    public HealthCategoryRow HealthOverviewRow { get; private set; } = null!;

    public IReadOnlyList<HealthCategoryRow> HealthDecideRows { get; private set; } = Array.Empty<HealthCategoryRow>();

    public IReadOnlyList<HealthCategoryRow> HealthFileRows { get; private set; } = Array.Empty<HealthCategoryRow>();

    private List<HealthCategoryRow> _healthRows = new();

    private void InitHealthInbox()
    {
        var s = LibraryHealthSections;
        HealthOverviewRow = new HealthCategoryRow(null, "Overview") { IsSelected = true };
        HealthDecideRows = new[]
        {
            new HealthCategoryRow(s.Duplicates, "Duplicate Files"),
            new HealthCategoryRow(s.SeriesConflicts, "Series Conflicts"),
            new HealthCategoryRow(s.ContentType, "Content Type"),
            new HealthCategoryRow(s.Proposals, "Metadata Proposals"),
            new HealthCategoryRow(s.AdPages, "Advertisement Pages"),
            new HealthCategoryRow(s.ReportedPages, "Reported pages"),
            new HealthCategoryRow(s.SimilarSeries, "Find Similar Series"),
            new HealthCategoryRow(s.Publishers, "Publisher logos"),
            new HealthCategoryRow(s.ReadingLists, "Reading list repairs"),
            new HealthCategoryRow(s.CollectionGaps, "Collection gaps"),
            new HealthCategoryRow(s.BookDuplicates, "Duplicate books"),
            new HealthCategoryRow(s.ChapterAlignment, "Chapter alignment"),
            new HealthCategoryRow(s.MetadataConsistency, "Metadata consistency"),
        };
        HealthFileRows = new[]
        {
            new HealthCategoryRow(s.Missing, "Missing Files"),
            new HealthCategoryRow(s.EmptyRows, "Empty Rows"),
            new HealthCategoryRow(s.RecentlyRemoved, "Recently Removed"),
            new HealthCategoryRow(s.LeftoverFiles, "Leftover files"),
        };
        _healthRows = new List<HealthCategoryRow> { HealthOverviewRow };
        _healthRows.AddRange(HealthDecideRows);
        _healthRows.AddRange(HealthFileRows);

        NeedsReview.PropertyChanged += (_, _) => RefreshHealthCategoryCounts();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(HasMissingFileItems) or nameof(EmptyRowCount) or nameof(HasRecentlyRemovedItems) or nameof(HasPageReportItems) or nameof(HasSimilarSeriesCandidates))
            {
                RefreshHealthCategoryCounts();
            }
        };
        RefreshHealthCategoryCounts();
    }

    private void RefreshHealthCategoryCounts()
    {
        if (_healthRows.Count == 0)
        {
            return;
        }

        string Count(bool has, object? value) => has ? value?.ToString() ?? string.Empty : string.Empty;
        var s = LibraryHealthSections;
        void Set(LibraryHealthSectionState section, string text)
        {
            foreach (var row in _healthRows)
            {
                if (ReferenceEquals(row.Section, section))
                {
                    row.CountText = text;
                }
            }
        }

        Set(s.Duplicates, Count(NeedsReview.HasDuplicateFileItems, NeedsReview.DuplicateCountLabel));
        Set(s.SeriesConflicts, Count(NeedsReview.HasSeriesConflictItems, NeedsReview.ConflictCountLabel));
        Set(s.ContentType, Count(NeedsReview.HasContentTypeItems, NeedsReview.ContentTypeCountLabel));
        Set(s.Proposals, Count(NeedsReview.HasPendingProposalItems, NeedsReview.PendingProposalCountLabel));
        Set(s.AdPages, Count(NeedsReview.HasAdPageItems, NeedsReview.AdPageCountLabel));
        Set(s.ReportedPages, Count(HasPageReportItems, PageReportItems.Count));
        Set(s.SimilarSeries, Count(HasSimilarSeriesCandidates, SimilarSeriesCandidates.Count));
        Set(s.Missing, Count(HasMissingFileItems, MissingFileItems.Count));
        Set(s.EmptyRows, Count(EmptyRowCount > 0, EmptyRowCount));
        Set(s.RecentlyRemoved, Count(HasRecentlyRemovedItems, RecentlyRemovedItems.Count));
    }

    partial void OnActiveLibraryHealthTabChanged(LibraryHealthTab value) => EnsureHealthSelection(value);

    private void EnsureHealthSelection(LibraryHealthTab tab)
    {
        if (_healthRows.Count == 0)
        {
            return;
        }

        if (tab == LibraryHealthTab.Overview)
        {
            if (_healthRows.Any(r => r.Section is not null && r.IsSelected))
            {
                SyncHealthSelection(null);
            }

            return;
        }

        var current = _healthRows.FirstOrDefault(r => r.IsSelected);
        if (current?.Section is { } selected && selected.Tab == tab)
        {
            return;
        }

        var pool = tab == LibraryHealthTab.Review ? HealthDecideRows : HealthFileRows;
        var pick = pool.FirstOrDefault(r => r.HasCount) ?? pool[0];
        pick.Section!.IsOpen = true;
        SyncHealthSelection(pick.Section);
    }

    private void SyncHealthSelection(LibraryHealthSectionState? section)
    {
        foreach (var row in _healthRows)
        {
            row.IsSelected = ReferenceEquals(row.Section, section);
        }

        foreach (var state in LibraryHealthSections.All)
        {
            state.IsSelected = ReferenceEquals(state, section);
        }
    }

    [RelayCommand]
    private void SelectHealthCategory(HealthCategoryRow? row)
    {
        if (row is null)
        {
            return;
        }

        if (row.Section is { } section)
        {
            ChooseLibraryHealthTab(section.Tab);
            section.IsOpen = true;
            SyncHealthSelection(section);
        }
        else
        {
            ChooseLibraryHealthTab(LibraryHealthTab.Overview);
            SyncHealthSelection(null);
        }
    }

    [RelayCommand]
    private void ShowLibraryHealthTab() => LibraryTabs.Select(LibraryTabKeys.Health);

    private static string LibraryTabForAnchor(string anchorKey)
    {
        if (anchorKey.StartsWith("library.health", StringComparison.Ordinal))
        {
            return LibraryTabKeys.Health;
        }

        return anchorKey switch
        {
            "library.relatedSeries" or "library.scanning" => LibraryTabKeys.Scanning,
            "library.virtualTags" => LibraryTabKeys.Tags,
            _ => LibraryTabKeys.Folders,
        };
    }
}
