using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Plugins;
using Paperbunkr.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed record CoverPickerCandidate(int IssueId, string Label)
{
    public bool IsCurrent { get; init; }

    public int Number { get; init; }

    public string SourceKey => IssueId.ToString();
}

public partial class CoverPickerViewModel : ViewModelBase
{
    private readonly int _targetIssueId;
    private readonly int? _targetSeriesId;
    private readonly Action _onApplied;
    private readonly Func<string, bool>? _applyImagePath;

    public CoverPickerViewModel(System.Collections.Generic.IReadOnlyList<CoverPickerCandidate> candidates, Func<string, bool> applyImagePath, Action onApplied)
    {
        _applyImagePath = applyImagePath;
        _onApplied = onApplied;
        SeriesCandidates = new ObservableCollection<CoverPickerCandidate>(candidates);
        ReadingListCandidates = new ObservableCollection<CoverPickerCandidate>();
        ExternalProviderCandidates = new ObservableCollection<CoverCandidate>();
    }

    public CoverPickerViewModel(int targetIssueId, int? seriesId, Action onApplied, (ExternalMetadataProvider Provider, string ExternalId)? externalProviderCoverContext = null)
    {
        _targetIssueId = targetIssueId;
        _onApplied = onApplied;
        SeriesCandidates = new ObservableCollection<CoverPickerCandidate>();
        ReadingListCandidates = new ObservableCollection<CoverPickerCandidate>();
        ExternalProviderCandidates = new ObservableCollection<CoverCandidate>();
        HasExternalProviderTab = externalProviderCoverContext is not null || PluginProviderRegistry.Shared.CoverProviders.Count > 0;
        Load(seriesId);

        if (externalProviderCoverContext is { } context)
        {
            SelectedTabIndex = 3;
            _ = LoadExternalProviderCandidatesAsync(context);
        }

        _ = LoadPluginCandidatesAsync(PluginProviderRegistry.Shared);
    }

    public CoverPickerViewModel(int targetSeriesId, Action onApplied, (ExternalMetadataProvider Provider, string ExternalId)? externalProviderCoverContext = null)
    {
        _targetIssueId = 0;
        _targetSeriesId = targetSeriesId;
        _onApplied = onApplied;
        SeriesCandidates = new ObservableCollection<CoverPickerCandidate>();
        ReadingListCandidates = new ObservableCollection<CoverPickerCandidate>();
        ExternalProviderCandidates = new ObservableCollection<CoverCandidate>();
        HasExternalProviderTab = externalProviderCoverContext is not null || PluginProviderRegistry.Shared.CoverProviders.Count > 0;
        Load(targetSeriesId);
        if (externalProviderCoverContext is { } context)
        {
            SelectedTabIndex = 3;
            _ = LoadExternalProviderCandidatesAsync(context);
        }

        _ = LoadPluginCandidatesAsync(PluginProviderRegistry.Shared);
    }

    internal async Task LoadPluginCandidatesAsync(PluginProviderRegistry registry)
    {
        var providers = registry.CoverProviders;
        if (providers.Count == 0)
        {
            return;
        }

        PluginCoverRequest request;
        using (var db = PaperbunkrDb.CreateContext())
        {
            var issue = _targetIssueId == 0 ? null : db.Issues.Find(_targetIssueId);
            int? seriesId = _targetSeriesId ?? issue?.SeriesId;
            var series = seriesId is int sid ? db.Series.Find(sid) : null;
            request = new PluginCoverRequest(series?.Name ?? string.Empty, issue?.EffectiveNumber(), issue?.EffectiveYear(), issue?.Id, seriesId);
        }

        IsLoadingExternalProviderCandidates = true;
        try
        {
            foreach (var provider in providers)
            {
                var covers = await registry.CallAsync(provider.PluginKey, $"{provider.DisplayName} covers", ct => provider.GetCovers(request, ct));
                foreach (var cover in covers ?? Array.Empty<PluginCover>())
                {
                    string source = cover.Label is { Length: > 0 } label ? $"{provider.DisplayName} - {label}" : provider.DisplayName;
                    ExternalProviderCandidates.Add(new CoverCandidate(cover.ThumbnailUrl, cover.FullUrl, cover.Label ?? "Cover", source));
                }
            }

            OnPropertyChanged(nameof(HasExternalProviderCandidates));
            OnPropertyChanged(nameof(ShowNoExternalProviderCandidatesMessage));
        }
        finally
        {
            IsLoadingExternalProviderCandidates = false;
        }
    }

    public ObservableCollection<CoverPickerCandidate> SeriesCandidates { get; }

    public ObservableCollection<CoverPickerCandidate> ReadingListCandidates { get; }

    public ObservableCollection<CoverCandidate> ExternalProviderCandidates { get; }

    public bool HasSeriesCandidates => SeriesCandidates.Count > 0;

    public bool HasReadingListCandidates => ReadingListCandidates.Count > 0;

    public bool HasExternalProviderTab { get; }

    public bool IsSeriesTarget => _targetSeriesId is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    private string? _previewKey;

    public bool HasPreview => !string.IsNullOrEmpty(PreviewKey);

    public void Preview(CoverPickerCandidate? candidate) => PreviewKey = candidate?.SourceKey;

    [ObservableProperty]
    private bool _isLoadingExternalProviderCandidates;

    partial void OnIsLoadingExternalProviderCandidatesChanged(bool value) =>
        OnPropertyChanged(nameof(ShowNoExternalProviderCandidatesMessage));

    public bool HasExternalProviderCandidates => ExternalProviderCandidates.Count > 0;

    public bool ShowNoExternalProviderCandidatesMessage => !IsLoadingExternalProviderCandidates && !HasExternalProviderCandidates;

    [ObservableProperty]
    private int _selectedTabIndex;

    public bool IsBrowseFileTabActive => SelectedTabIndex == 0;

    public bool IsSeriesTabActive => SelectedTabIndex == 1;

    public bool IsReadingListTabActive => SelectedTabIndex == 2;

    public bool IsExternalProviderTabActive => SelectedTabIndex == 3;

    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsBrowseFileTabActive));
        OnPropertyChanged(nameof(IsSeriesTabActive));
        OnPropertyChanged(nameof(IsReadingListTabActive));
        OnPropertyChanged(nameof(IsExternalProviderTabActive));
    }

    [RelayCommand]
    private void ShowBrowseFileTab() => SelectedTabIndex = 0;

    [RelayCommand]
    private void ShowSeriesTab() => SelectedTabIndex = 1;

    [RelayCommand]
    private void ShowReadingListTab() => SelectedTabIndex = 2;

    [RelayCommand]
    private void ShowExternalProviderTab() => SelectedTabIndex = 3;

    private async Task LoadExternalProviderCandidatesAsync((ExternalMetadataProvider Provider, string ExternalId) context)
    {
        IMultiCoverProvider? provider = context.Provider switch
        {
            ExternalMetadataProvider.MangaBaka => MangaBakaMetadataProvider.Shared,
            _ => null,
        };

        if (provider is null)
        {
            return;
        }

        IsLoadingExternalProviderCandidates = true;
        try
        {
            var candidates = await provider.GetCoverCandidatesAsync(context.ExternalId, CancellationToken.None);
            foreach (var candidate in candidates)
            {
                ExternalProviderCandidates.Add(candidate);
            }

            OnPropertyChanged(nameof(HasExternalProviderCandidates));
            OnPropertyChanged(nameof(ShowNoExternalProviderCandidatesMessage));
        }
        finally
        {
            IsLoadingExternalProviderCandidates = false;
        }
    }

    [RelayCommand]
    private async Task SelectExternalCandidateAsync(CoverCandidate candidate)
    {
        byte[]? bytes = await ProviderCoverCandidateCache.DownloadBytesAsync(candidate.FullUrl, CancellationToken.None);
        bool applied = bytes is not null && (_targetSeriesId is int seriesId
            ? new SeriesCoverService().TrySetCustomCoverFromBytes(seriesId, bytes)
            : new CoverThumbnailService().TrySetCustomCoverFromBytes(_targetIssueId, bytes));
        if (applied)
        {
            _onApplied();
        }
    }

    private void Load(int? seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();

        var seriesIssueIds = new System.Collections.Generic.HashSet<int>();
        if (seriesId is int sid)
        {
            foreach (var issue in context.Issues.Where(i => i.SeriesId == sid && i.Id != _targetIssueId).OrderBy(i => i.Number))
            {
                if (CoverThumbnailService.GetEffectiveCoverPath(issue.Id) is null)
                {
                    continue;
                }

                seriesIssueIds.Add(issue.Id);
                SeriesCandidates.Add(new CoverPickerCandidate(issue.Id, $"#{issue.EffectiveNumber()}"));
            }
        }

        System.Collections.Generic.IReadOnlyCollection<int> anchorIds = _targetSeriesId is int targetSeries
            ? context.Issues.Where(i => i.SeriesId == targetSeries).Select(i => i.Id).ToList()
            : new[] { _targetIssueId };
        var myReadingListIds = context.ReadingListItems
            .Where(ri => anchorIds.Contains(ri.IssueId))
            .Select(ri => ri.ReadingListId)
            .ToList();

        if (myReadingListIds.Count > 0)
        {
            var candidateIssueIds = context.ReadingListItems
                .Where(ri => myReadingListIds.Contains(ri.ReadingListId) && !anchorIds.Contains(ri.IssueId))
                .Select(ri => ri.IssueId)
                .Distinct()
                .Where(id => !seriesIssueIds.Contains(id))
                .ToList();

            foreach (int issueId in candidateIssueIds)
            {
                if (CoverThumbnailService.GetEffectiveCoverPath(issueId) is null)
                {
                    continue;
                }

                var issue = context.Issues.Find(issueId);
                var seriesName = issue?.SeriesId is int otherSeriesId ? context.Series.Find(otherSeriesId)?.Name : null;
                ReadingListCandidates.Add(new CoverPickerCandidate(issueId, $"{seriesName ?? "Unknown"} #{issue?.EffectiveNumber()}"));
            }
        }
    }

    [RelayCommand]
    private void SelectCandidate(CoverPickerCandidate candidate)
    {
        string? path = CoverThumbnailService.GetEffectiveCoverPath(candidate.IssueId);
        bool applied = path is not null && (_applyImagePath is not null ? _applyImagePath(path) : _targetSeriesId is int seriesId
            ? new SeriesCoverService().TrySetCustomCover(seriesId, path)
            : new CoverThumbnailService().TrySetCustomCover(_targetIssueId, path));
        if (applied)
        {
            _onApplied();
        }
    }

    [RelayCommand]
    private async Task BrowseFileAsync()
    {
        string? path = await new FilePickerService().PickImageFileAsync("Choose Cover Image");
        bool applied = path is not null && (_applyImagePath is not null ? _applyImagePath(path) : _targetSeriesId is int seriesId
            ? new SeriesCoverService().TrySetCustomCover(seriesId, path)
            : new CoverThumbnailService().TrySetCustomCover(_targetIssueId, path));
        if (applied)
        {
            _onApplied();
        }
    }

    [RelayCommand]
    private void ResetCover()
    {
        if (_targetSeriesId is int seriesId)
        {
            new SeriesCoverService().Reset(seriesId);
            _onApplied();
        }
    }
}
