using System;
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

    [ObservableProperty]
    private bool _isVisible;

    partial void OnIsVisibleChanged(bool value) => _changed();
}

public sealed record HiddenRecommendationRow(int SeriesId, string SeriesName, string DismissedText);

public sealed partial class HomePreferencesViewModel : ObservableObject
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private bool _loading;

    public HomePreferencesViewModel(Func<PaperbunkrDbContext> contextFactory) => _contextFactory = contextFactory;

    public ObservableCollection<HomeSectionRow> Sections { get; } = new();

    public ObservableCollection<HiddenRecommendationRow> HiddenRecommendations { get; } = new();

    public bool HasHiddenRecommendations => HiddenRecommendations.Count > 0;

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
                Sections.Add(new HomeSectionRow(key, !layout.Hidden.Contains(key), SaveLayout));
            }

            SeasonalFlourish = settings.HomeSeasonalFlourish;

            HiddenRecommendations.Clear();
            foreach (var row in DismissedRecommendations.List(context))
            {
                HiddenRecommendations.Add(new HiddenRecommendationRow(row.SeriesId, row.SeriesName,
                    $"Hidden {row.DismissedUtc.ToLocalTime():d MMM yyyy}"));
            }

            OnPropertyChanged(nameof(HasHiddenRecommendations));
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
            SaveLayout();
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
            SaveLayout();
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
                Sections.Add(new HomeSectionRow(key, true, SaveLayout));
            }
        }
        finally
        {
            _loading = false;
        }

        SaveLayout();
    }

    private void SaveLayout()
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
        });
    }
}
