using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryHealthSectionState : ObservableObject
{
    public LibraryHealthSectionState(string key, LibraryHealthTab tab, string anchor)
    {
        Key = key;
        Tab = tab;
        Anchor = anchor;
    }

    public string Key { get; }

    public LibraryHealthTab Tab { get; }

    public string Anchor { get; }

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isSelected;

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;
}

public sealed class LibraryHealthSections
{
    public LibraryHealthSections()
    {
        Duplicates = new("duplicates", LibraryHealthTab.Review, "library.healthDuplicates");
        SeriesConflicts = new("seriesConflicts", LibraryHealthTab.Review, "library.healthSeriesConflicts");
        ContentType = new("contentType", LibraryHealthTab.Review, "library.healthContentType");
        Proposals = new("proposals", LibraryHealthTab.Review, "library.healthProposals");
        AdPages = new("adPages", LibraryHealthTab.Review, "library.healthAdPages");
        ReportedPages = new("reportedPages", LibraryHealthTab.Review, "library.healthReportedPages");
        SimilarSeries = new("similarSeries", LibraryHealthTab.Review, "library.healthSimilarSeries");
        Publishers = new("publishers", LibraryHealthTab.Review, "library.healthPublishers");
        ReadingLists = new("readingLists", LibraryHealthTab.Review, "library.healthReadingLists");
        CollectionGaps = new("collectionGaps", LibraryHealthTab.Review, "library.healthCollectionGaps");
        MetadataConsistency = new("metadataConsistency", LibraryHealthTab.Review, "library.healthMetadataConsistency");
        ChapterAlignment = new("chapterAlignment", LibraryHealthTab.Review, "library.healthChapterAlignment");
        BookDuplicates = new("bookDuplicates", LibraryHealthTab.Review, "library.healthBookDuplicates");
        Missing = new("missing", LibraryHealthTab.Files, "library.healthMissing");
        EmptyRows = new("emptyRows", LibraryHealthTab.Files, "library.healthEmptyRows");
        RecentlyRemoved = new("recentlyRemoved", LibraryHealthTab.Files, "library.healthRecentlyRemoved");
        LeftoverFiles = new("leftoverFiles", LibraryHealthTab.Files, "library.healthLeftoverFiles");
        All = new[]
        {
            Duplicates, SeriesConflicts, ContentType, Proposals, AdPages, ReportedPages, SimilarSeries, Publishers, ReadingLists, CollectionGaps, MetadataConsistency, ChapterAlignment, BookDuplicates,
            Missing, EmptyRows, RecentlyRemoved, LeftoverFiles,
        };
        ChapterAlignmentDismissed = new("chapterAlignmentDismissed", LibraryHealthTab.Review, ChapterAlignment.Anchor);
        MissingDismissed = new("missingDismissed", LibraryHealthTab.Files, Missing.Anchor);
        EmptyRowsDismissed = new("emptyRowsDismissed", LibraryHealthTab.Files, EmptyRows.Anchor);
        CollectionGapsDismissed = new("collectionGapsDismissed", LibraryHealthTab.Review, CollectionGaps.Anchor);
        MetadataConsistencyDismissed = new("metadataConsistencyDismissed", LibraryHealthTab.Review, MetadataConsistency.Anchor);
    }

    public LibraryHealthSectionState CollectionGaps { get; }

    public LibraryHealthSectionState MetadataConsistency { get; }

    public LibraryHealthSectionState ChapterAlignment { get; }

    public LibraryHealthSectionState BookDuplicates { get; }

    public LibraryHealthSectionState ChapterAlignmentDismissed { get; }

    public LibraryHealthSectionState CollectionGapsDismissed { get; }

    public LibraryHealthSectionState MetadataConsistencyDismissed { get; }

    public LibraryHealthSectionState Duplicates { get; }

    public LibraryHealthSectionState SeriesConflicts { get; }

    public LibraryHealthSectionState ContentType { get; }

    public LibraryHealthSectionState Proposals { get; }

    public LibraryHealthSectionState AdPages { get; }

    public LibraryHealthSectionState ReportedPages { get; }

    public LibraryHealthSectionState SimilarSeries { get; }

    public LibraryHealthSectionState Publishers { get; }

    public LibraryHealthSectionState ReadingLists { get; }

    public LibraryHealthSectionState Missing { get; }

    public LibraryHealthSectionState EmptyRows { get; }

    public LibraryHealthSectionState RecentlyRemoved { get; }

    public LibraryHealthSectionState LeftoverFiles { get; }

    public LibraryHealthSectionState MissingDismissed { get; }

    public LibraryHealthSectionState EmptyRowsDismissed { get; }

    public IReadOnlyList<LibraryHealthSectionState> All { get; }

    public LibraryHealthSectionState? Find(string? anchorOrKey)
    {
        if (string.IsNullOrEmpty(anchorOrKey))
        {
            return null;
        }

        foreach (var section in All)
        {
            if (string.Equals(section.Anchor, anchorOrKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(section.Key, anchorOrKey, StringComparison.OrdinalIgnoreCase))
            {
                return section;
            }
        }

        return null;
    }
}
