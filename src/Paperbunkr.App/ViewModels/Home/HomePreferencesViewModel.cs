using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels.Home;

public sealed partial class HomeSectionRow : ObservableObject
{
    private readonly Action _changed;

    public HomeSectionRow(string key, bool isVisible, Action changed)
    {
        Key = key;
        _isVisible = isVisible;
        _changed = changed;
    }

    public string Key { get; }

    public string Name => HomeSectionKey.DisplayName(Key);

    public string Description => HomeSectionKey.Description(Key);

    [ObservableProperty]
    private bool _isVisible;

    partial void OnIsVisibleChanged(bool value) => _changed();
}

public sealed record HiddenRecommendationRow(int SeriesId, string SeriesName, string DismissedText);

public sealed partial class HomeMapBlock : ObservableObject
{
    public HomeMapBlock(string key, int height, int columns, bool foldAfter)
    {
        Key = key;
        Height = height;
        Columns = Enumerable.Range(0, columns).ToList();
        FoldAfter = foldAfter;
    }

    public string Key { get; }

    public int Height { get; }

    public IReadOnlyList<int> Columns { get; }

    public bool FoldAfter { get; }

    [ObservableProperty]
    private bool _isHighlighted;
}

public sealed partial class HomePreferencesViewModel : ObservableObject
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private bool _loading;

    public HomePreferencesViewModel(Func<PaperbunkrDbContext> contextFactory) => _contextFactory = contextFactory;

    public ObservableCollection<HomeSectionRow> Sections { get; } = new();

    public ObservableCollection<HomeMapBlock> Map { get; } = new();

    public event Action<bool>? LayoutChanged;

    private static readonly IReadOnlyDictionary<string, (int Height, int Columns)> MapShapes = new Dictionary<string, (int, int)>
    {
        [HomeSectionKey.Spotlight] = (46, 7),
        [HomeSectionKey.NeedsAttention] = (14, 1),
        [HomeSectionKey.ContinueReading] = (26, 6),
        [HomeSectionKey.UpNext] = (22, 3),
        [HomeSectionKey.PullListThisWeek] = (26, 3),
        [HomeSectionKey.RecentlyAdded] = (26, 6),
        [HomeSectionKey.BookUpNext] = (24, 5),
        [HomeSectionKey.Collections] = (24, 6),
        [HomeSectionKey.BecauseYouRead] = (34, 6),
        [HomeSectionKey.ReadingList] = (22, 4),
    };

    public const int MapFirstScreenHeight = 78;

    public void RebuildMap()
    {
        var blocks = new List<HomeMapBlock>();
        int y = 34;
        bool folded = false;
        foreach (var row in Sections.Where(r => r.IsVisible))
        {
            var (height, columns) = MapShapes.TryGetValue(row.Key, out var shape) ? shape : (24, 5);
            y += height;
            bool fold = !folded && y > MapFirstScreenHeight;
            folded |= fold;
            blocks.Add(new HomeMapBlock(row.Key, height, columns, fold));
        }

        Map.Clear();
        foreach (var block in blocks)
        {
            Map.Add(block);
        }
    }

    public void Highlight(string? key)
    {
        foreach (var block in Map)
        {
            block.IsHighlighted = key is not null && block.Key == key;
        }
    }

    public ObservableCollection<HiddenRecommendationRow> HiddenRecommendations { get; } = new();

    public bool HasHiddenRecommendations => HiddenRecommendations.Count > 0;

    public string HiddenLabel => $"Hidden recommendations ({HiddenRecommendations.Count})";

    [ObservableProperty]
    private bool _showHidden;

    [RelayCommand]
    private void ToggleHidden() => ShowHidden = !ShowHidden;

    [ObservableProperty]
    private bool _seasonalFlourish;

    public void Load()
    {
        _loading = true;
        try
        {
            using var context = _contextFactory();
            var settings = context.GetOrCreateAppSettings();
            var layout = HomeLayout.Resolve(settings.HomeSectionOrder, settings.HomeHiddenSections);
            Sections.Clear();
            foreach (string key in layout.Order)
            {
                Sections.Add(new HomeSectionRow(key, !layout.Hidden.Contains(key), () => SaveLayout(true)));
            }

            SeasonalFlourish = settings.HomeSeasonalFlourish;

            HiddenRecommendations.Clear();
            foreach (var row in DismissedRecommendations.List(context))
            {
                HiddenRecommendations.Add(new HiddenRecommendationRow(row.SeriesId, row.SeriesName,
                    $"Hidden {row.DismissedUtc.ToLocalTime():d MMM yyyy}"));
            }

            OnPropertyChanged(nameof(HasHiddenRecommendations));
            OnPropertyChanged(nameof(HiddenLabel));
            RebuildMap();
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnSeasonalFlourishChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        using var context = _contextFactory();
        context.GetOrCreateAppSettings().HomeSeasonalFlourish = value;
        context.SaveChanges();
    }

    [RelayCommand]
    private void MoveUp(HomeSectionRow? row) => Move(row, -1);

    [RelayCommand]
    private void MoveDown(HomeSectionRow? row) => Move(row, 1);

    private void Move(HomeSectionRow? row, int delta)
    {
        if (row is null)
        {
            return;
        }

        int from = Sections.IndexOf(row);
        int to = from + delta;
        if (from < 0 || to < 0 || to >= Sections.Count)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            Sections.Move(from, to);
            SaveLayout(false);
        });
    }

    public void MoveTo(HomeSectionRow dragged, HomeSectionRow target)
    {
        int from = Sections.IndexOf(dragged);
        int to = Sections.IndexOf(target);
        if (from < 0 || to < 0 || from == to)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            Sections.Move(from, to);
            SaveLayout(false);
        });
    }

    [RelayCommand]
    private void ResetLayout()
    {
        _loading = true;
        try
        {
            Sections.Clear();
            foreach (string key in HomeSectionKey.Default)
            {
                Sections.Add(new HomeSectionRow(key, !HomeSectionKey.DefaultHidden.Contains(key), () => SaveLayout(true)));
            }
        }
        finally
        {
            _loading = false;
        }

        SaveLayout(true);
    }

    private void SaveLayout(bool visibilityChanged)
    {
        if (_loading)
        {
            return;
        }

        var (orderCsv, hiddenCsv) = HomeLayout.Serialize(Sections.Select(s => s.Key), Sections.Where(s => !s.IsVisible).Select(s => s.Key));
        using var context = _contextFactory();
        var settings = context.GetOrCreateAppSettings();
        settings.HomeSectionOrder = orderCsv;
        settings.HomeHiddenSections = hiddenCsv;
        context.SaveChanges();
        RebuildMap();
        LayoutChanged?.Invoke(visibilityChanged);
    }

    [RelayCommand]
    private void Unhide(HiddenRecommendationRow? row)
    {
        if (row is null)
        {
            return;
        }

        using (var context = _contextFactory())
        {
            DismissedRecommendations.Restore(context, row.SeriesId);
        }

        Dispatcher.UIThread.Post(() =>
        {
            HiddenRecommendations.Remove(row);
            OnPropertyChanged(nameof(HasHiddenRecommendations));
            OnPropertyChanged(nameof(HiddenLabel));
        });
    }
}
