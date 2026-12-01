using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using cYo.Common.Runtime;
using cYo.Projects.ComicRack.Engine.Database;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.SmartLists.CeImport;

namespace Paperbunkr.App.ViewModels;

public enum MigrationStage
{
    Locate,
    Preview,
    Conflicts,
    Commit,
    Results,
}

public partial class MigrationViewModel : ViewModelBase
{
    private readonly IFilePickerService _filePicker;
    private readonly Action? _onCompleted;

    private ComicDatabase? _loadedDatabase;
    private IReadOnlyList<CeSmartListDraft> _loadedSmartLists = Array.Empty<CeSmartListDraft>();
    private readonly HashSet<SeriesConflictCandidate> _mergeDecisions = new();
    private readonly HashSet<SeriesConflictCandidate> _keepSeparateDecisions = new();

    public MigrationViewModel(IFilePickerService filePicker, Action? onCompleted = null)
    {
        _filePicker = filePicker;
        _onCompleted = onCompleted;
        Conflicts = new ObservableCollection<SeriesConflictRowViewModel>();
        ResetToLocate();
    }

    public ObservableCollection<SeriesConflictRowViewModel> Conflicts { get; }
    public ObservableCollection<string> SmartListPreviewNotes { get; } = new();

    [ObservableProperty]
    private MigrationStage _stage = MigrationStage.Locate;

    public bool IsLocate => Stage == MigrationStage.Locate;
    public bool IsPreview => Stage == MigrationStage.Preview;
    public bool IsConflicts => Stage == MigrationStage.Conflicts;
    public bool IsCommit => Stage == MigrationStage.Commit;
    public bool IsResults => Stage == MigrationStage.Results;

    partial void OnStageChanged(MigrationStage value)
    {
        OnPropertyChanged(nameof(IsLocate));
        OnPropertyChanged(nameof(IsPreview));
        OnPropertyChanged(nameof(IsConflicts));
        OnPropertyChanged(nameof(IsCommit));
        OnPropertyChanged(nameof(IsResults));
    }

    [ObservableProperty]
    private string _selectedPath = string.Empty;

    [ObservableProperty]
    private bool _defaultPathFound;

    [ObservableProperty]
    private string? _errorMessage;

    public bool HasErrorMessage => !string.IsNullOrEmpty(ErrorMessage);

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasErrorMessage));

    public bool HasConflicts => Conflicts.Count > 0;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _seriesCountLabel = "0";

    [ObservableProperty]
    private string _issueCountLabel = "0";

    [ObservableProperty]
    private string _guessedContentTypeLabel = "0";

    [ObservableProperty]
    private string _smartListImportableLabel = "0";

    [ObservableProperty]
    private string _smartListSkippedLabel = "0";

    [ObservableProperty]
    private string _seriesCreatedLabel = "0";

    [ObservableProperty]
    private string _issuesCreatedLabel = "0";

    [ObservableProperty]
    private string _seriesMergedLabel = "0";

    [ObservableProperty]
    private string _conflictsPendingLabel = "0";

    [ObservableProperty]
    private bool _isGeneratingCovers;

    [ObservableProperty]
    private int _coverGenerationDone;

    [ObservableProperty]
    private int _coverGenerationTotal;

    public double CoverGenerationFraction => CoverGenerationTotal > 0 ? (double)CoverGenerationDone / CoverGenerationTotal : 0;

    partial void OnCoverGenerationDoneChanged(int value) => OnPropertyChanged(nameof(CoverGenerationFraction));

    partial void OnCoverGenerationTotalChanged(int value) => OnPropertyChanged(nameof(CoverGenerationFraction));

    public void ResetToLocate()
    {
        Stage = MigrationStage.Locate;
        ErrorMessage = null;
        _loadedDatabase = null;
        _loadedSmartLists = Array.Empty<CeSmartListDraft>();
        Conflicts.Clear();
        _mergeDecisions.Clear();
        _keepSeparateDecisions.Clear();
        OnPropertyChanged(nameof(HasConflicts));

        string defaultPath = GetDefaultCePath();
        DefaultPathFound = File.Exists(defaultPath);
        SelectedPath = DefaultPathFound ? defaultPath : string.Empty;
    }

    public static string GetDefaultCePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, ApplicationInfo.CeCompanyName, ApplicationInfo.CeProductName, "ComicDb.xml");
    }

    [RelayCommand]
    private async Task Browse()
    {
        string? path = await _filePicker.PickOpenFileAsync("Locate ComicDb.xml", "xml", "ComicRack CE Library");
        if (path is not null)
        {
            SelectedPath = path;
        }
    }

    [RelayCommand]
    private async Task Scan()
    {
        ErrorMessage = null;

        if (string.IsNullOrWhiteSpace(SelectedPath) || !File.Exists(SelectedPath))
        {
            ErrorMessage = "That file couldn't be found.";
            return;
        }

        try
        {
            CeLibraryLoadResult loaded = CeLibraryMigrator.LoadFromXmlWithSmartLists(SelectedPath);
            _loadedDatabase = loaded.Database;
            _loadedSmartLists = loaded.SmartLists;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Couldn't read that file: {FlattenMessages(ex)}";
            return;
        }

        IsBusy = true;
        var database = _loadedDatabase;
        MigrationPreview preview;
        try
        {
            preview = await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                return new CeLibraryMigrator().Preview(database, context, _loadedSmartLists);
            });
        }
        finally
        {
            IsBusy = false;
        }

        SeriesCountLabel = preview.SeriesCount.ToString();
        IssueCountLabel = preview.IssueCount.ToString();
        GuessedContentTypeLabel = preview.SeriesWithGuessedContentType.ToString();

        IReadOnlyList<CeSmartListPreviewRow> smartListRows = preview.SmartLists ?? Array.Empty<CeSmartListPreviewRow>();
        SmartListImportableLabel = smartListRows.Count(r => r.WillImport).ToString();
        SmartListSkippedLabel = smartListRows.Count(r => !r.WillImport).ToString();
        SmartListPreviewNotes.Clear();
        foreach (CeSmartListPreviewRow row in smartListRows)
        {
            if (row.ImportedName != row.SourceName)
                SmartListPreviewNotes.Add($"Name collision: “{row.SourceName}” will be imported as “{row.ImportedName}”.");
            if (row.RefusedReason is not null)
                SmartListPreviewNotes.Add(row.RefusedReason);
            foreach (var warning in row.Warnings)
                SmartListPreviewNotes.Add((warning with { ListName = row.ImportedName }).ToString());
        }

        Conflicts.Clear();
        _mergeDecisions.Clear();
        _keepSeparateDecisions.Clear();
        foreach (var candidate in preview.ConflictCandidates)
        {
            Conflicts.Add(new SeriesConflictRowViewModel(
                candidate.IncomingName,
                candidate.MatchedName,
                candidate.Similarity,
                onMerge: _ => _mergeDecisions.Add(candidate),
                onKeepSeparate: _ => _keepSeparateDecisions.Add(candidate)));
        }

        OnPropertyChanged(nameof(HasConflicts));
        Stage = MigrationStage.Preview;
    }

    [RelayCommand]
    private void ContinueFromPreview()
    {
        Stage = Conflicts.Count > 0 ? MigrationStage.Conflicts : MigrationStage.Commit;
    }

    [RelayCommand]
    private void ContinueFromConflicts() => Stage = MigrationStage.Commit;

    [RelayCommand]
    private void KeepAllSeparate() => SeriesConflictRowViewModel.ApplyBulkAction(Conflicts, ConflictBulkAction.KeepAllSeparate);

    [RelayCommand]
    private void MergeAllAboveNinety() => SeriesConflictRowViewModel.ApplyBulkAction(Conflicts, ConflictBulkAction.MergeAboveNinetyPercent);

    [RelayCommand]
    private async Task Commit()
    {
        if (_loadedDatabase is null)
        {
            return;
        }

        IsBusy = true;
        var database = _loadedDatabase;

        var result = await Task.Run(() =>
        {
            using var context = PaperbunkrDb.CreateContext();
            var options = BuildMigrationOptions(context);
            return new CeLibraryMigrator().Migrate(database, context, options, _loadedSmartLists);
        });

        IsBusy = false;

        Services.Covers.CoverCacheMaintenance.PurgeForRebuild();

        SeriesCreatedLabel = result.SeriesCreated.ToString();
        IssuesCreatedLabel = result.IssuesCreated.ToString();
        SeriesMergedLabel = result.SeriesMerged.ToString();
        ConflictsPendingLabel = result.ConflictsPending.ToString();

        Stage = MigrationStage.Results;
        _onCompleted?.Invoke();
    }

    [RelayCommand]
    private async Task GenerateCovers()
    {
        if (IsGeneratingCovers)
        {
            return;
        }

        IsGeneratingCovers = true;
        CoverGenerationDone = 0;
        CoverGenerationTotal = 0;
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            CoverGenerationDone = p.Done;
            CoverGenerationTotal = p.Total;
        });

        try
        {
            await new CoverThumbnailService().GenerateAllAsync(progress);
        }
        finally
        {
            IsGeneratingCovers = false;
        }
    }

    private static string FlattenMessages(Exception ex)
    {
        var messages = new List<string>();
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(" - ", messages);
    }

    private MigrationOptions BuildMigrationOptions(Paperbunkr.Data.PaperbunkrDbContext context)
    {
        var options = new MigrationOptions();
        var mergeGroupsBySeed = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in _mergeDecisions)
        {
            var existingMatch = context.Series.FirstOrDefault(s => s.Name == candidate.MatchedName);
            if (existingMatch is not null)
            {
                options.MergeIntoExisting[candidate.IncomingName] = existingMatch.Id;
                continue;
            }

            if (!mergeGroupsBySeed.TryGetValue(candidate.IncomingName, out var group)
                && !mergeGroupsBySeed.TryGetValue(candidate.MatchedName, out group))
            {
                group = new List<string> { candidate.IncomingName };
                mergeGroupsBySeed[candidate.IncomingName] = group;
            }

            if (!group.Contains(candidate.MatchedName, StringComparer.OrdinalIgnoreCase))
            {
                group.Add(candidate.MatchedName);
            }

            mergeGroupsBySeed[candidate.MatchedName] = group;
        }

        foreach (var group in mergeGroupsBySeed.Values.Distinct())
        {
            options.MergeGroups.Add(group);
        }

        foreach (var candidate in _keepSeparateDecisions)
        {
            options.ResolvedKeepSeparate.Add(candidate);
        }

        return options;
    }
}
