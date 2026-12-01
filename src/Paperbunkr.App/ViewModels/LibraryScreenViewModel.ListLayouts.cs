using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel : IListLayoutHost
{
    public ListLayoutsViewModel ListLayouts { get; private set; } = null!;

    private ListLayoutsViewModel? _comicDetailLayouts;
    private ListLayoutsViewModel? _mangaDetailLayouts;
    private bool _showMangaDetailLayouts;

    public ListLayoutsViewModel? ComicDetailLayouts
    {
        get => _comicDetailLayouts;
        set
        {
            if (SetProperty(ref _comicDetailLayouts, value))
            {
                RaiseDetailLayoutBindings();
            }
        }
    }

    public ListLayoutsViewModel? MangaDetailLayouts
    {
        get => _mangaDetailLayouts;
        set
        {
            if (SetProperty(ref _mangaDetailLayouts, value))
            {
                RaiseDetailLayoutBindings();
            }
        }
    }

    public bool HasDetailLayouts => ComicDetailLayouts is not null || MangaDetailLayouts is not null;

    public bool ShowMangaDetailLayouts
    {
        get => _showMangaDetailLayouts;
        set
        {
            if (SetProperty(ref _showMangaDetailLayouts, value))
            {
                RaiseDetailLayoutBindings();
            }
        }
    }

    public bool ShowComicDetailLayouts => !ShowMangaDetailLayouts;

    public ListLayoutsViewModel? ActiveDetailLayouts => ShowMangaDetailLayouts ? MangaDetailLayouts : ComicDetailLayouts;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ShowDetailLayoutsFor(string kind) => ShowMangaDetailLayouts = kind == "manga";

    public sealed record DetailLayoutChoice(int SeriesId, int? LayoutId, bool Manga);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SetSeriesDetailLayout(DetailLayoutChoice choice)
    {
        if ((choice.Manga ? MangaDetailLayouts : ComicDetailLayouts) is not { } layouts)
        {
            return;
        }

        if (choice.LayoutId is int layoutId)
        {
            layouts.UseForSeries(choice.SeriesId, layoutId);
        }
        else
        {
            layouts.FollowDefault(choice.SeriesId);
        }
    }

    private void RaiseDetailLayoutBindings()
    {
        OnPropertyChanged(nameof(HasDetailLayouts));
        OnPropertyChanged(nameof(ShowComicDetailLayouts));
        OnPropertyChanged(nameof(ActiveDetailLayouts));
    }

    private bool _applyingListLayout;

    private string? _appliedLayoutKey;

    WorkspaceScreen IListLayoutHost.LayoutScreen => WorkspaceScreen.Library;

    public string LayoutSelectionKey =>
        _activeCollectionId is int collectionId ? $"collection:{collectionId}"
        : _activeContentType is { } contentType ? $"content:{contentType}"
        : "all";

    string IListLayoutHost.CaptureLayoutJson() => ListLayoutStateJson.Serialize(CaptureListLayout());

    void IListLayoutHost.ApplyLayoutJson(string json)
    {
        ApplyListLayout(ListLayoutStateJson.Deserialize(json));
        SaveLibrarySettings();
        RebuildView(ViewTrigger.SortGroup);
    }

    private void InitializeListLayouts(Services.ListLayoutService? service)
    {
        ListLayouts = new ListLayoutsViewModel(this, service, _promptForName)
        {
            CloseMenu = () => ActiveDropdown = null,
        };

        if (ListLayouts.Initialize() is { } json)
        {
            ApplyListLayout(ListLayoutStateJson.Deserialize(json));
        }

        _appliedLayoutKey = LayoutSelectionKey;
        ListLayouts.MarkApplied();
    }

    private void ApplyLayoutForSelection()
    {
        string key = LayoutSelectionKey;
        if (key == _appliedLayoutKey)
        {
            return;
        }

        _appliedLayoutKey = key;
        if (ListLayouts.ResolveForSelection() is { } json)
        {
            ListLayouts.ApplyWithoutTracking(() => ApplyListLayout(ListLayoutStateJson.Deserialize(json)));
        }
    }

    private ListLayoutState CaptureListLayout() => new(
        Columns: DetailsColumns.Count == 0
            ? null
            : DetailsColumns.Select(c => new ListLayoutColumn(c.Field, c.IsVisible, c.Width)).ToList(),
        ViewMode: ViewMode,
        CoverFit: GridCoverFit,
        CaptionFields: _captionFields,
        HideCaptions: !ShowTileTitles,
        TileElements: _tileElements,
        SortField: IssueList.SortField,
        SortDirection: IssueList.SortDirection,
        GroupField: IssueList.GroupField,
        SortVirtualTagId: IssueList.SortVirtualTagId,
        GroupVirtualTagId: IssueList.GroupVirtualTagId);

    private void ApplyListLayout(ListLayoutState s)
    {
        _applyingListLayout = true;
        try
        {
#pragma warning disable MVVMTK0034
            _viewMode = s.ViewMode;
            _gridCoverFit = s.CoverFit;
            _showTileTitles = !s.HideCaptions;
#pragma warning restore MVVMTK0034
            _captionFields = s.CaptionFields;
            _tileElements = s.TileElements;
            ApplyLayoutColumns(s.Columns);
            IssueList.ConfigureSortGroup(s.SortField, s.SortDirection, s.GroupField);
            IssueList.SortVirtualTagId = s.SortVirtualTagId;
            IssueList.GroupVirtualTagId = s.GroupVirtualTagId;
        }
        finally
        {
            _applyingListLayout = false;
        }

        RaiseListLayoutBindings();
    }

    private void RaiseListLayoutBindings()
    {
        foreach (var name in new[]
        {
            nameof(ViewMode), nameof(GridCoverFit), nameof(DisplayModeLabel),
            nameof(ShowTileTitles),
            nameof(IsGrouped), nameof(ActiveSortLabel), nameof(ActiveGroupLabel), nameof(ShowAlphabetIndex),
        })
        {
            OnPropertyChanged(name);
        }

        RaiseCaptionBindings();
        RaiseTileElementBindings();
        RaiseViewModeDerivedChanged();
        RaiseChipAndEmptyState();
    }

    private readonly Dictionary<IssueListSortField, double> _detailsColumnWidths = new();

    private double DetailsColumnWidthFor(IssueListSortField field) =>
        _detailsColumnWidths.TryGetValue(field, out double width) ? width : DefaultDetailsColumnWidth(field);

    public static double DefaultDetailsColumnWidth(IssueListSortField field) => WideDetailsColumns.Contains(field) ? 220 : 150;

    private void ApplyLayoutColumns(IReadOnlyList<ListLayoutColumn>? columns)
    {
        var target = new List<ListLayoutColumn>();
        if (columns is null)
        {
            _detailsColumnWidths.Clear();
            var visible = IssueListFieldCatalog.DefaultDetailsColumns;
            target.AddRange(visible.Select(f => new ListLayoutColumn(f, true, DefaultDetailsColumnWidth(f))));
        }
        else
        {
            target.AddRange(columns);
        }

        var named = target.Select(c => c.Field).ToHashSet();
        foreach (var descriptor in IssueListFieldCatalog.ColumnFields)
        {
            if (named.Add(descriptor.Field))
            {
                target.Add(new ListLayoutColumn(descriptor.Field, false, DefaultDetailsColumnWidth(descriptor.Field)));
            }
        }

        target.RemoveAll(c => !IssueListFieldCatalog.SortFields.TryGetValue(c.Field, out var d) || d.Display is null);

        foreach (var column in target)
        {
            _detailsColumnWidths[column.Field] = column.Width;
        }

        bool sameOrder = target.Count == DetailsColumns.Count
            && target.Select(c => c.Field).SequenceEqual(DetailsColumns.Select(c => c.Field));
        if (sameOrder)
        {
            bool changed = false;
            for (int i = 0; i < target.Count; i++)
            {
                var column = DetailsColumns[i];
                changed |= column.IsVisible != target[i].Visible || !column.Width.Equals(target[i].Width);
                column.Width = target[i].Width;
                column.IsVisible = target[i].Visible;
            }

            if (changed)
            {
                DetailsColumnsChanged?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        foreach (var column in DetailsColumns)
        {
            column.PropertyChanged -= OnDetailsColumnChanged;
        }

        DetailsColumns.Clear();
        foreach (var column in target)
        {
            AddDetailsColumn(column.Field, column.Visible);
        }

        _detailsColumnsSetting = SerializeDetailsColumns();
        DetailsColumnsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void MoveDetailsColumn(DetailsColumn column, int newIndex)
    {
        int oldIndex = DetailsColumns.IndexOf(column);
        newIndex = Math.Clamp(newIndex, 0, DetailsColumns.Count - 1);
        if (oldIndex < 0 || oldIndex == newIndex)
        {
            return;
        }

        DetailsColumns.Move(oldIndex, newIndex);
        SaveLibrarySettings();
        DetailsColumnsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void MoveDetailsColumnTo(DetailsColumn column, DetailsColumn target) =>
        MoveDetailsColumn(column, DetailsColumns.IndexOf(target));

    public void SetDetailsColumnWidth(DetailsColumn column, double width, bool commit)
    {
        width = ListLayoutStateJson.ClampWidth(width);
        column.Width = width;
        _detailsColumnWidths[column.Field] = width;
        if (commit)
        {
            ListLayouts.TrackChange();
        }
    }

    private IReadOnlyList<IssueListSortField>? _captionFields;

    public IReadOnlyList<IssueListSortField>? CaptionFields => _captionFields;

    public bool HasCustomCaptions => _captionFields is not null;

    public bool HasBuiltInCaptions => _captionFields is null;

    public IssueListSortField? CaptionField1 => CaptionFieldAt(0);

    public IssueListSortField? CaptionField2 => CaptionFieldAt(1);

    public IssueListSortField? CaptionField3 => CaptionFieldAt(2);

    private IssueListSortField? CaptionFieldAt(int index) =>
        _captionFields is { } fields && index < fields.Count ? fields[index] : null;

    private int CaptionLineCount => _captionFields?.Count ?? 2;

    private void RaiseCaptionBindings()
    {
        foreach (var name in new[]
        {
            nameof(CaptionFields), nameof(HasCustomCaptions), nameof(HasBuiltInCaptions),
            nameof(CaptionField1), nameof(CaptionField2), nameof(CaptionField3),
            nameof(PosterTitleTextHeight), nameof(EffectiveShowTileTitles), nameof(PosterCardHeight),
        })
        {
            OnPropertyChanged(name);
        }
    }

    private IReadOnlyList<TileTextElement>? _tileElements;

    public IReadOnlyList<TileTextElement> TileElements => _tileElements ?? ListLayoutState.DefaultTileElements;

    public bool TileShowsTitle => TileElements.Contains(TileTextElement.Title);

    private void RaiseTileElementBindings()
    {
        OnPropertyChanged(nameof(TileElements));
        OnPropertyChanged(nameof(TileShowsTitle));
    }

    public ListOptionsViewModel CreateListOptions(Action close) =>
        ListOptionsViewModel.ForLibrary(CaptureListLayout(), IsTilesView ? "tiles" : IsGridView ? "thumbnails" : "details", ApplyListOptions, close);

    public void ApplyListOptions(ListLayoutState edited)
    {
        var s = ListLayoutStateJson.Normalize(edited);
        _applyingListLayout = true;
        try
        {
#pragma warning disable MVVMTK0034
            _showTileTitles = !s.HideCaptions;
#pragma warning restore MVVMTK0034
            _captionFields = s.CaptionFields;
            _tileElements = s.TileElements;
            ApplyLayoutColumns(s.Columns);
        }
        finally
        {
            _applyingListLayout = false;
        }

        OnPropertyChanged(nameof(ShowTileTitles));
        RaiseCaptionBindings();
        RaiseTileElementBindings();
        SaveLibrarySettings();
    }
}
