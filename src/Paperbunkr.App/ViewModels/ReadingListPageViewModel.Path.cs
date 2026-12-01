using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListPageViewModel
{
    public const string PathMode = "Path";
    public const string CoversMode = "Covers";

    private readonly Dictionary<int, HashSet<string>> _collapsedByList = new();

    public ObservableCollection<PathItem> PathItems { get; } = new();

    public ObservableCollection<CoverTileItem> CoverTiles { get; } = new();

    private string? _viewMode;

    public string ViewMode
    {
        get
        {
            if (_viewMode is null)
            {
                using var context = PaperbunkrDb.CreateContext();
                _viewMode = context.GetOrCreateAppSettings().ReadingListViewMode == CoversMode ? CoversMode : PathMode;
            }

            return _viewMode;
        }
    }

    public bool IsPathMode => ViewMode == PathMode;

    public bool IsCoversMode => ViewMode == CoversMode;

    [RelayCommand]
    private void SetViewMode(string? mode)
    {
        string next = mode == CoversMode ? CoversMode : PathMode;
        if (next == ViewMode)
        {
            return;
        }

        _viewMode = next;
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.GetOrCreateAppSettings().ReadingListViewMode = next;
            context.SaveChanges();
        }

        OnPropertyChanged(nameof(ViewMode));
        OnPropertyChanged(nameof(IsPathMode));
        OnPropertyChanged(nameof(IsCoversMode));
        RebuildPath();
    }

    private void RebuildPath()
    {
        var collapsed = _activeReadingListId is int id && _collapsedByList.TryGetValue(id, out var set)
            ? set
            : new HashSet<string>();

        PathItems.Clear();
        foreach (var item in ReadingPathBuilder.Build(_rows, collapsed, IsEditing))
        {
            PathItems.Add(item);
        }

        CoverTiles.Clear();
        foreach (var tile in ReadingPathBuilder.BuildCovers(_rows))
        {
            CoverTiles.Add(tile);
        }
    }

    [RelayCommand]
    private void ToggleChapter(ChapterHeaderItem? header)
    {
        if (header is null || IsEditing || _activeReadingListId is not int id)
        {
            return;
        }

        if (!_collapsedByList.TryGetValue(id, out var set))
        {
            _collapsedByList[id] = set = new HashSet<string>(StringComparer.Ordinal);
        }

        if (!set.Remove(header.Label))
        {
            if (header.IsCurrent)
            {
                return;
            }

            set.Add(header.Label);
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(RebuildPath);
    }

    public PathItem? ScrollTarget => PathItems.OfType<UpNextItem>().FirstOrDefault() ?? PathItems.FirstOrDefault();

    public int CoverScrollIndex => Math.Max(0, CoverTiles.ToList().FindIndex(t => t.IsNextUp));
}
