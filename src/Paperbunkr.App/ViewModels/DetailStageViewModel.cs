using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed record StageTracker(string Service, string Progress);

public partial class DetailStageViewModel : ViewModelBase
{
    private readonly IDetailHeaderSource _source;

    public DetailStageViewModel(IDetailHeaderSource source, Action markRead, Action? backToSeries = null, Action? quickRate = null)
    {
        _source = source;
        MarkReadCommand = new RelayCommand(markRead);
        BackToSeriesCommand = new RelayCommand(() => backToSeries?.Invoke());
        QuickRateCommand = new RelayCommand(() => quickRate?.Invoke());
        _source.PropertyChanged += OnSourceChanged;
    }

    public IRelayCommand MarkReadCommand { get; }

    public IRelayCommand BackToSeriesCommand { get; }

    public IRelayCommand QuickRateCommand { get; }

    public DetailHeroAction? PrimaryAction { get; private set; }

    public CoverPickerViewModel? CoverContext { get; private set; }

    public ObservableCollection<DetailHeroAction> SecondaryActions { get; } = new();

    public ObservableCollection<StageTracker> Trackers { get; } = new();

    public bool HasTrackers => Trackers.Count > 0;

    [ObservableProperty]
    private string _seriesName = string.Empty;

    [ObservableProperty]
    private string _kindLabel = string.Empty;

    [ObservableProperty]
    private bool _isIssueFocused;

    [ObservableProperty]
    private string _focusLabel = string.Empty;

    [ObservableProperty]
    private string _markLabel = "Mark all read";

    [ObservableProperty]
    private bool _canMark = true;

    [ObservableProperty]
    private string _timeLeftLabel = string.Empty;

    [ObservableProperty]
    private string _missingLabel = string.Empty;

    public bool HasMissing => MissingLabel.Length > 0;

    public int ReadCount { get; private set; }

    public int TotalCount { get; private set; }

    public double ReadPercent => TotalCount > 0 ? 100.0 * ReadCount / TotalCount : 0;

    public double ReadFraction => TotalCount > 0 ? (double)ReadCount / TotalCount : 0;

    public string CountLabel => $"of {TotalCount:N0} read";

    public string ProgressName => $"{ReadCount} of {TotalCount} read";

    public bool HasProgress => TotalCount > 0;

    partial void OnMissingLabelChanged(string value) => OnPropertyChanged(nameof(HasMissing));

    public void SetProgress(int read, int total)
    {
        ReadCount = read;
        TotalCount = total;
        OnPropertyChanged(nameof(ReadCount));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(ReadPercent));
        OnPropertyChanged(nameof(ReadFraction));
        OnPropertyChanged(nameof(CountLabel));
        OnPropertyChanged(nameof(ProgressName));
        OnPropertyChanged(nameof(HasProgress));
    }

    public void SetTrackers(IEnumerable<StageTracker> trackers)
    {
        Trackers.Clear();
        foreach (var tracker in trackers)
        {
            Trackers.Add(tracker);
        }

        OnPropertyChanged(nameof(HasTrackers));
    }

    public void RefreshActions()
    {
        var actions = _source.Actions;
        PrimaryAction = actions.FirstOrDefault(a => a.IsPrimary);
        SecondaryActions.Clear();
        foreach (var action in actions.Where(a => !a.IsPrimary))
        {
            SecondaryActions.Add(action);
        }

        CoverContext = actions.Select(a => a.FlyoutContext).OfType<CoverPickerViewModel>().FirstOrDefault();
        OnPropertyChanged(nameof(CoverContext));
        OnPropertyChanged(nameof(PrimaryAction));
    }

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IDetailHeaderSource.Actions))
        {
            RefreshActions();
        }
    }
}
