using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.ViewModels;

public partial class BulkSeriesPropertiesScreenViewModel : ViewModelBase
{
    private readonly Action _goBack;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Action<int>? _enqueueMetadataWriteBack;
    private List<int> _seriesIds = new();

    public BulkSeriesPropertiesScreenViewModel(Action goBack, Action<int>? enqueueMetadataWriteBack = null)
        : this(goBack, PaperbunkrDb.CreateContext, enqueueMetadataWriteBack)
    {
    }

    internal BulkSeriesPropertiesScreenViewModel(Action goBack, Func<PaperbunkrDbContext> contextFactory, Action<int>? enqueueMetadataWriteBack = null)
    {
        _goBack = goBack;
        _contextFactory = contextFactory;
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack;
    }

    public ObservableCollection<SeriesBulkFieldViewModel> Fields { get; } = new();

    public bool HasUnsavedChanges() => Fields.Any(f => f.IsStaged);

    [ObservableProperty]
    private string _headerLabel = string.Empty;

    public int ChangeCount => Fields.Count(f => f.IsStaged);

    public bool HasChanges => ChangeCount > 0;

    public string ChangeText => ChangeCount switch
    {
        0 => "Nothing to change yet",
        1 => "1 field will change",
        var n => $"{n} fields will change",
    };

    public string ApplyLabel => ChangeCount switch
    {
        0 => "Apply",
        1 => "Apply 1 change",
        var n => $"Apply {n} changes",
    };

    [RelayCommand]
    private void ClearStaged()
    {
        foreach (var field in Fields.Where(f => f.IsStaged))
        {
            field.IsStaged = false;
        }
    }

    private void RaiseChangeCounts()
    {
        OnPropertyChanged(nameof(ChangeCount));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(ChangeText));
        OnPropertyChanged(nameof(ApplyLabel));
    }

    public void Load(IReadOnlyList<int> seriesIds)
    {
        _seriesIds = seriesIds.ToList();

        using var context = _contextFactory();
        var series = context.Series.Where(s => _seriesIds.Contains(s.Id)).ToList();
        if (series.Count == 0)
        {
            return;
        }

        HeaderLabel = series.Count == 1 ? $"Editing {series[0].Name}" : $"Editing {series.Count} series";

        Fields.Clear();
        foreach (var descriptor in SeriesBulkFieldRegistry.All)
        {
            var field = new SeriesBulkFieldViewModel(descriptor);
            var values = series.Select(descriptor.Get).ToList();
            bool allSame = values.All(v => string.Equals(v, values[0], StringComparison.Ordinal));
            field.Value = allSame ? (values[0] ?? string.Empty) : string.Empty;

            field.IsStaged = false;
            field.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SeriesBulkFieldViewModel.IsStaged))
                {
                    RaiseChangeCounts();
                }
            };
            Fields.Add(field);
        }

        RaiseChangeCounts();
    }

    [RelayCommand]
    private void Save()
    {
        using var context = _contextFactory();
        var series = context.Series.Where(s => _seriesIds.Contains(s.Id)).ToList();
        var stagedFields = Fields.Where(f => f.IsStaged).ToList();

        foreach (var field in stagedFields)
        {
            foreach (var s in series)
            {
                field.Descriptor.Set(s, field.Value);
            }
        }

        context.SaveChanges();

        if (_enqueueMetadataWriteBack is not null
            && stagedFields.Any(f => f.Descriptor.Label is "Content Type" or "Reading Mode"))
        {
            foreach (int issueId in context.Issues.Where(i => _seriesIds.Contains(i.SeriesId)).Select(i => i.Id).ToList())
            {
                _enqueueMetadataWriteBack(issueId);
            }
        }

        foreach (var field in stagedFields)
        {
            field.IsStaged = false;
        }

        _goBack();
    }

    [RelayCommand]
    private void Cancel() => _goBack();
}
