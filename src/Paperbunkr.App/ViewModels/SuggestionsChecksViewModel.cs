using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.ViewModels;

public partial class SuggestionsChecksViewModel : ViewModelBase
{
    private readonly Action<string, string> _notify;
    private readonly IActivityService _activity;
    private readonly Action<int> _openEvent;
    private readonly Action<int> _openContinuity;
    private readonly Action<StoryEventIdentitySweepSummary> _afterIdentityWork;
    private readonly Action _changed;
    private readonly Action _storyEventsChanged;
    private CancellationTokenSource? _metronScanCancellation;

    public SuggestionsChecksViewModel(
        Action<string, string> notify,
        IActivityService activity,
        Action<int> openEvent,
        Action<int> openContinuity,
        Action<StoryEventIdentitySweepSummary> afterIdentityWork,
        Action changed,
        Action? storyEventsChanged = null)
    {
        _notify = notify;
        _activity = activity;
        _openEvent = openEvent;
        _openContinuity = openContinuity;
        _afterIdentityWork = afterIdentityWork;
        _changed = changed;
        _storyEventsChanged = storyEventsChanged ?? (() => { });
    }

    internal Func<Func<Task>, Task>? IdentityRunner { get; set; }

    internal Func<StoryEventChecks.EventOrderInputs>? OrderInputs { get; set; }

    internal Func<IReadOnlyDictionary<ComicProvider, IArcIdentitySource>>? IdentitySources { get; set; }

    public ObservableCollection<StoryEventCandidateRowViewModel> NewStoryEventCandidates { get; } = new();

    public ObservableCollection<StoryEventDuplicateRowViewModel> PossibleDuplicates { get; } = new();

    public ObservableCollection<ContinuitySuggestionRowViewModel> NewContinuitySuggestions { get; } = new();

    public ObservableCollection<ContinuityUniverseLinkSuggestionRowViewModel> ProviderUniverseLinkSuggestions { get; } = new();

    public ObservableCollection<ContinuityUniverseAutoLinkRowViewModel> AutoLinkedUniverses { get; } = new();

    public bool HasAutoLinkedUniverses => AutoLinkedUniverses.Count > 0;

    public bool HasNoNewStoryEventCandidates => NewStoryEventCandidates.Count == 0;

    public bool HasPossibleDuplicates => PossibleDuplicates.Count > 0;

    public bool HasNoNewContinuitySuggestions => NewContinuitySuggestions.Count == 0;

    public bool HasNoProviderUniverseLinkSuggestions => ProviderUniverseLinkSuggestions.Count == 0;

    public string PossibleDuplicatesSummary => PossibleDuplicates.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public int SelectedContinuitySuggestionCount => NewContinuitySuggestions.Count(row => row.IsSelected);

    public bool HasSelectedContinuitySuggestions => SelectedContinuitySuggestionCount > 0;

    public int TotalCount => NewStoryEventCandidates.Count + PossibleDuplicates.Count + NewContinuitySuggestions.Count + ProviderUniverseLinkSuggestions.Count;

    public bool IsEmpty => TotalCount == 0;

    [ObservableProperty]
    private bool _isFindingDuplicates;

    [ObservableProperty]
    private bool _isCheckingMetron;

    [ObservableProperty]
    private string? _metronCheckResult;

    [ObservableProperty]
    private string? _storyEventCheckResult;

    [ObservableProperty]
    private int? _focusedDuplicateEventId;

    private void RaiseCounts()
    {
        OnPropertyChanged(nameof(HasNoNewStoryEventCandidates));
        OnPropertyChanged(nameof(HasPossibleDuplicates));
        OnPropertyChanged(nameof(HasNoNewContinuitySuggestions));
        OnPropertyChanged(nameof(HasNoProviderUniverseLinkSuggestions));
        OnPropertyChanged(nameof(HasAutoLinkedUniverses));
        OnPropertyChanged(nameof(PossibleDuplicatesSummary));
        OnPropertyChanged(nameof(SelectedContinuitySuggestionCount));
        OnPropertyChanged(nameof(HasSelectedContinuitySuggestions));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(IsEmpty));
        RaiseReviewTabs();
        RaiseStoryEventSelectionState();
        _changed();
    }

    private int _candidatesGeneration;

    public async Task RefreshStoryEventCandidatesAsync()
    {
        if (!CanChangeStoryEvents) return;
        int generation = ++_candidatesGeneration;
        try
        {
            var candidates = await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                return StoryArcGroupingResolver.GetCandidates(context);
            }).ConfigureAwait(true);

            if (generation != _candidatesGeneration || !CanChangeStoryEvents)
            {
                return;
            }

            NewStoryEventCandidates.Clear();
            foreach (var candidate in candidates)
            {
                NewStoryEventCandidates.Add(new StoryEventCandidateRowViewModel(candidate, AcceptStoryEventCandidateAsync, DismissStoryEventCandidate, RaiseCounts));
            }

            RaiseCounts();
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Continuity: async suggestions refresh failed ({ex.GetType().Name}: {ex.Message}) - refreshing synchronously.");
            if (generation == _candidatesGeneration)
            {
                RefreshStoryEventCandidates();
            }
        }
    }

    public void RefreshStoryEventCandidates()
    {
        if (!CanChangeStoryEvents) return;
        _candidatesGeneration++;
        using var context = PaperbunkrDb.CreateContext();
        NewStoryEventCandidates.Clear();
        foreach (var candidate in StoryArcGroupingResolver.GetCandidates(context))
        {
            NewStoryEventCandidates.Add(new StoryEventCandidateRowViewModel(candidate, AcceptStoryEventCandidateAsync, DismissStoryEventCandidate, RaiseCounts));
        }

        RaiseCounts();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNewTab), nameof(IsDuplicatesTab), nameof(IsUniversesTab),
        nameof(ShowNewSection), nameof(ShowDuplicatesSection), nameof(ShowUniversesSection),
        nameof(ShowMetronContinuitySuggestions), nameof(ShowProviderUniverseLinkSuggestions))]
    private string _reviewTab = "new";

    public bool IsNewTab => ReviewTab == "new";

    public bool IsDuplicatesTab => ReviewTab == "duplicates";

    public bool IsUniversesTab => ReviewTab == "universes";

    public bool ShowNewSection => IsNewTab && !HasNoNewStoryEventCandidates;

    public bool ShowDuplicatesSection => IsDuplicatesTab && HasPossibleDuplicates;

    public bool ShowUniversesSection => IsUniversesTab && (!HasNoNewContinuitySuggestions || !HasNoProviderUniverseLinkSuggestions);

    public bool ShowMetronContinuitySuggestions => ShowUniversesSection && !HasNoNewContinuitySuggestions;

    public bool ShowProviderUniverseLinkSuggestions => IsUniversesTab;

    public string NewTabLabel => $"New events {NewStoryEventCandidates.Count}";

    public string DuplicatesTabLabel => $"Possible duplicates {PossibleDuplicates.Count}";

    public string UniversesTabLabel => $"Shared universes {NewContinuitySuggestions.Count + ProviderUniverseLinkSuggestions.Count}";

    [RelayCommand]
    private void ShowReviewTab(string tab) => ReviewTab = tab;

    public void AcceptFirst()
    {
        if (ShowNewSection)
        {
            NewStoryEventCandidates[0].AcceptCommand.Execute(null);
        }
        else if (ShowDuplicatesSection && PossibleDuplicates[0].IsPair)
        {
            PossibleDuplicates[0].MergeCommand.Execute(null);
        }
        else if (ShowUniversesSection)
        {
            if (ProviderUniverseLinkSuggestions.Count > 0)
                ProviderUniverseLinkSuggestions[0].AcceptCommand.Execute(null);
            else if (NewContinuitySuggestions.Count > 0)
                NewContinuitySuggestions[0].AcceptCommand.Execute(null);
        }
    }

    public void DismissFirst()
    {
        if (ShowNewSection)
        {
            NewStoryEventCandidates[0].DismissCommand.Execute(null);
        }
        else if (ShowDuplicatesSection && PossibleDuplicates[0].IsPair)
        {
            PossibleDuplicates[0].NotTheSameCommand.Execute(null);
        }
        else if (ShowUniversesSection)
        {
            if (ProviderUniverseLinkSuggestions.Count > 0)
                ProviderUniverseLinkSuggestions[0].DismissCommand.Execute(null);
            else if (NewContinuitySuggestions.Count > 0)
                NewContinuitySuggestions[0].DismissCommand.Execute(null);
        }
    }

    private void RaiseReviewTabs()
    {
        foreach (string name in new[]
        {
            nameof(ShowNewSection), nameof(ShowDuplicatesSection), nameof(ShowUniversesSection),
            nameof(ShowMetronContinuitySuggestions), nameof(ShowProviderUniverseLinkSuggestions),
            nameof(NewTabLabel), nameof(DuplicatesTabLabel), nameof(UniversesTabLabel),
        })
        {
            OnPropertyChanged(name);
        }
    }

    private static IReadOnlyList<string> EventCovers(int storyEventId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.EventMemberships.AsNoTracking().Where(m => m.StoryEventId == storyEventId && m.Issue != null)
            .OrderBy(m => m.Position)
            .Select(m => new { m.Issue!.Id, m.Issue.FilePath, m.Issue.FileSize })
            .Take(10)
            .ToList()
            .Select(i => CoverFingerprint.Stem(i.Id, i.FilePath, i.FileSize))
            .ToList();
    }

    private static IReadOnlyList<string> SeriesCovers(int seriesId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return context.Issues.AsNoTracking().Where(i => i.SeriesId == seriesId && !i.IsPlaceholder)
            .Select(i => new { i.Id, i.FilePath, i.FileSize })
            .Take(8)
            .ToList()
            .Select(i => CoverFingerprint.Stem(i.Id, i.FilePath, i.FileSize))
            .ToList();
    }

    private async Task AcceptStoryEventCandidateAsync(StoryEventCandidateRowViewModel row)
    {
        var (storyEventId, message) = await CreateStoryEventFromCandidateAsync(row.Candidate);

        _notify("Story event created", message);
        Dispatcher.UIThread.Post(() =>
        {
            NewStoryEventCandidates.Remove(row);
            RefreshPossibleDuplicates();
            _openEvent(storyEventId);
        });

        _ = CheckEventIdentityInBackground(storyEventId);
    }

    private async Task<(int Id, string Message)> CreateStoryEventFromCandidateAsync(StoryEventCandidate candidate)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            var verified = VerifyStoryEventCandidate is { } verify
                ? await verify(context, candidate)
                : (await ArcExternalVerificationService.VerifyAsync(context, new[] { candidate }, CancellationToken.None)).Single();

            using var transaction = context.Database.BeginTransaction();
            var storyEvent = StoryEventResolver.GetOrCreateForIssues(context, verified.ArcName, verified.Members.Select(m => m.Issue.Id));
            storyEvent.ComicVineArcId ??= verified.ComicVineArcId;
            storyEvent.MetronArcId ??= verified.MetronArcId;
            context.SaveChanges();

            var detected = MemberRoleDetection.AddDetectedMembers(
                context, storyEvent.Id,
                verified.Members.OrderBy(m => m.Position ?? int.MaxValue).ThenBy(m => m.Issue.Year ?? int.MaxValue).Select(m => m.Issue.Id).ToList());
            transaction.Commit();
            return (storyEvent.Id, $"\"{verified.ArcName}\" added with {verified.Members.Count} issue(s). {detected}");
        }
    }

    private void DismissStoryEventCandidate(StoryEventCandidateRowViewModel row)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            StoryArcGroupingResolver.Dismiss(context, row.Candidate.ArcName, row.Candidate.Publisher);
        }

        Dispatcher.UIThread.Post(() =>
        {
            NewStoryEventCandidates.Remove(row);
            RaiseCounts();
        });
    }

    public void RefreshPossibleDuplicates()
    {
        using var context = PaperbunkrDb.CreateContext();
        PossibleDuplicates.Clear();
        foreach (var item in StoryEventIdentityResolver.FindReviewItems(context))
        {
            PossibleDuplicates.Add(new StoryEventDuplicateRowViewModel(item, MergeDuplicate, DismissDuplicate, CheckDuplicateAgain)
            {
                CoverKeysA = EventCovers(item.EventAId),
                CoverKeysB = item.EventBId is int other ? EventCovers(other) : Array.Empty<string>(),
            });
        }

        RaiseCounts();
    }

    private async Task<T> RunIdentityWork<T>(Func<Task<T>> work)
    {
        T result = default!;
        await (IdentityRunner ?? (w => Task.Run(w)))(async () => result = await work());
        return result;
    }

    private IReadOnlyDictionary<ComicProvider, IArcIdentitySource> CreateIdentitySources()
    {
        if (IdentitySources is not null)
        {
            return IdentitySources();
        }

        using var context = PaperbunkrDb.CreateContext();
        return ProviderArcIdentitySource.CreateAvailable(context);
    }

    [RelayCommand]
    private async Task CheckStoryEventsAsync()
    {
        if (!CanChangeStoryEvents)
        {
            return;
        }

        IsFindingDuplicates = true;
        StoryEventCheckResult = null;
        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, "Checking story events");
        try
        {
            var sources = CreateIdentitySources();
            var progress = new Progress<(int Done, int Total)>(p => job.Report(p.Done, p.Total, "Checking story events"));
            var orderInputs = OrderInputs?.Invoke();
            var result = await RunIdentityWork(() => StoryEventChecks.RunDetailedAsync(sources, orderInputs, progress, CancellationToken.None));
            job.Succeed(result.Text, itemsProcessed: result.Identity.Checked, itemsFailed: result.Identity.Failed);
            StoryEventCheckResult = result.Text;
            _afterIdentityWork(result.Identity);
            RefreshPossibleDuplicates();
        }
        catch (Exception ex)
        {
            job.Fail($"Checking story events failed: {ex.Message}", ex: ex);
            StoryEventCheckResult = $"Checking failed: {ex.Message}";
        }
        finally
        {
            IsFindingDuplicates = false;
        }
    }

    [RelayCommand]
    private async Task CheckMetronAsync()
    {
        if (IsCheckingMetron) return;
        _metronScanCancellation?.Dispose();
        _metronScanCancellation = new CancellationTokenSource();
        var token = _metronScanCancellation.Token;
        IsCheckingMetron = true;
        MetronCheckResult = null;
        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, "Checking Metron universes");
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(token, job.CancellationToken);
        token = linkedCancellation.Token;
        try
        {
            var report = new Progress<(int Done, int Total, string Series)>(p =>
                job.Report(p.Done, p.Total, string.IsNullOrWhiteSpace(p.Series) ? "Checking Metron universes" : p.Series));
            var found = await Task.Run(async () =>
            {
                using var context = PaperbunkrDb.CreateContext();
                var provider = ComicProviderFactory.Create(context, ComicProvider.Metron, ComicVineRequestPriority.Low);
                if (provider is null)
                {
                    throw new InvalidOperationException(ComicProviderFactory.MissingCredentialsMessage(ComicProvider.Metron));
                }
                try
                {
                    return await ContinuityMetronSuggestionResolver.GetSuggestionsAsync(context, provider, token, report).ConfigureAwait(false);
                }
                finally { (provider as IDisposable)?.Dispose(); }
            }, token);

            StageContinuitySuggestions(found);
            MetronCheckResult = $"Checked the library; found {found.Count} Metron universe suggestion{(found.Count == 1 ? "" : "s")}.";
            job.Succeed(MetronCheckResult, itemsProcessed: found.Count);
            RaiseCounts();
        }
        catch (OperationCanceledException)
        {
            MetronCheckResult = "Metron check cancelled. Any findings already in the review queue were kept.";
        }
        catch (Exception ex)
        {
            MetronCheckResult = $"Metron check failed: {ex.Message}";
            job.Fail(MetronCheckResult, ex: ex);
        }
        finally
        {
            IsCheckingMetron = false;
        }
    }

    internal void StageContinuitySuggestions(IEnumerable<ContinuitySuggestion> suggestions)
    {
        foreach (var suggestion in suggestions)
        {
            if (NewContinuitySuggestions.Any(row => row.Suggestion.Series.Id == suggestion.Series.Id && row.Suggestion.MetronUniverseId == suggestion.MetronUniverseId)) continue;
            NewContinuitySuggestions.Add(new ContinuitySuggestionRowViewModel(suggestion, AcceptContinuitySuggestion, DismissContinuitySuggestion, RaiseCounts)
            {
                CoverKeys = SeriesCovers(suggestion.Series.Id),
            });
        }
        RaiseCounts();
    }

    public const string MetronNeededMessage = "Add your Metron API token under Preferences → Connections first.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLinkVerseDbToMetron))]
    private bool _isLinkingToMetron;

    public bool CanLinkVerseDbToMetron => !IsLinkingToMetron;

    internal Func<IProviderBridgeSource?>? BridgeSource { get; set; }

    private static IProviderBridgeSource? DefaultBridgeSource()
    {
        using var context = PaperbunkrDb.CreateContext();
        return ComicProviderFactory.Create(context, ComicProvider.Metron, ComicVineRequestPriority.Low) is MetronClient metron
            ? new MetronBridgeSource(metron)
            : null;
    }

    [RelayCommand]
    private async Task LinkVerseDbToMetronAsync()
    {
        if (IsLinkingToMetron) return;

        var source = (BridgeSource ?? DefaultBridgeSource)();
        if (source is null)
        {
            _notify("Metron isn't connected", MetronNeededMessage);
            return;
        }

        IsLinkingToMetron = true;
        using var job = _activity.StartJob(ActivityJobKind.SyncMetadata, "Linking VerseDB comics to Metron", cancellable: true);
        try
        {
            var report = await Task.Run(() => ProviderBridgeBackfill.RunAsync(
                () => PaperbunkrDb.CreateContext(),
                source,
                (done, total) => job.Report($"Checked {done} of {total}…"),
                job.CancellationToken), job.CancellationToken).ConfigureAwait(true);
            job.Succeed(report.Summary, itemsProcessed: report.Linked);
            _notify("VerseDB comics linked", report.Summary);
            await RefreshAutoLinkedUniversesAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            job.Fail("Cancelled. Comics already linked stay linked.");
        }
        catch (Exception ex)
        {
            string message = ex.GetBaseException().Message;
            job.Fail(message, ex: ex);
            _notify("Couldn't link VerseDB comics", message);
        }
        finally
        {
            IsLinkingToMetron = false;
        }
    }

    [RelayCommand]
    private async Task CheckProviderUniverseLinksAsync()
    {
        try
        {
            var (found, autoCreated, autoLinks) = await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                int created = ContinuityUniverseAutoLinker.Run(context).Count;
                return (ContinuityUniverseLinkSuggestionResolver.GetSuggestions(context), created, LoadAutoLinkInfo(context));
            });
            ProviderUniverseLinkSuggestions.Clear();
            StageProviderUniverseLinkSuggestions(found);
            StageAutoLinkedUniverses(autoLinks);
            string linked = autoCreated == 0 ? string.Empty : $" {autoCreated} universe link{(autoCreated == 1 ? " was" : "s were")} made automatically.";
            _notify("Universe links checked", $"Found {found.Count} provider universe link suggestion{(found.Count == 1 ? "" : "s")} from matched issues.{linked}");
        }
        catch (Exception ex)
        {
            _notify("Couldn't check universe links", ex.Message);
        }
    }

    public async Task RefreshAutoLinkedUniversesAsync()
    {
        try
        {
            var infos = await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                return LoadAutoLinkInfo(context);
            }).ConfigureAwait(true);
            StageAutoLinkedUniverses(infos);
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException or Microsoft.Data.Sqlite.SqliteException)
        {
            _notify("Couldn't load automatic universe links", ex.Message);
        }
    }

    private static IReadOnlyList<ContinuityUniverseAutoLinkInfo> LoadAutoLinkInfo(PaperbunkrDbContext context)
    {
        var links = ContinuityUniverseAutoLinker.List(context);
        string NameOf(ComicProvider provider, string id) =>
            context.IssueUniverseEvidence.AsNoTracking()
                .Where(e => e.Provider == provider && e.ExternalUniverseId == id)
                .Select(e => e.Name)
                .FirstOrDefault() ?? $"Universe {id}";
        return links.Select(link => new ContinuityUniverseAutoLinkInfo(
            link.Id, link.ContinuityId,
            link.MetronUniverseId, NameOf(ComicProvider.Metron, link.MetronUniverseId),
            link.VerseDbUniverseId, NameOf(ComicProvider.VerseDB, link.VerseDbUniverseId),
            link.IssueCount, link.NeedsReview)).ToList();
    }

    internal void StageAutoLinkedUniverses(IEnumerable<ContinuityUniverseAutoLinkInfo> infos)
    {
        AutoLinkedUniverses.Clear();
        foreach (var info in infos)
        {
            AutoLinkedUniverses.Add(new ContinuityUniverseAutoLinkRowViewModel(info, UndoAutoLinkedUniverse, row => _openContinuity(row.Info.ContinuityId)));
        }
        RaiseCounts();
    }

    private void UndoAutoLinkedUniverse(ContinuityUniverseAutoLinkRowViewModel row)
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            using var transaction = context.Database.BeginTransaction();
            ContinuityUniverseAutoLinker.Undo(context, row.Info.Id);
            transaction.Commit();
        }
        catch (Exception ex)
        {
            _notify("Couldn't undo the universe link", ex.Message);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            AutoLinkedUniverses.Remove(row);
            RaiseCounts();
            _notify("Universe link undone", $"Metron #{row.Info.MetronUniverseId} and VerseDB #{row.Info.VerseDbUniverseId} are no longer linked, and the pair will not be suggested again.");
        });
    }

    internal void StageProviderUniverseLinkSuggestions(IEnumerable<ContinuityUniverseLinkSuggestion> suggestions)
    {
        foreach (var suggestion in suggestions)
        {
            if (ProviderUniverseLinkSuggestions.Any(row =>
                row.Suggestion.MetronUniverseId == suggestion.MetronUniverseId
                && row.Suggestion.VerseDbUniverseId == suggestion.VerseDbUniverseId)) continue;
            ProviderUniverseLinkSuggestions.Add(new ContinuityUniverseLinkSuggestionRowViewModel(
                suggestion, AcceptProviderUniverseLinkSuggestion, DismissProviderUniverseLinkSuggestion));
        }
        RaiseCounts();
    }

    private void AcceptProviderUniverseLinkSuggestion(ContinuityUniverseLinkSuggestionRowViewModel row)
    {
        int continuityId;
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            using var transaction = context.Database.BeginTransaction();
            continuityId = ContinuityUniverseLinkSuggestionResolver.Accept(context, row.Suggestion);
            transaction.Commit();
        }
        catch (Exception ex)
        {
            _notify("Couldn't link provider universes", ex.Message);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            ProviderUniverseLinkSuggestions.Remove(row);
            RaiseCounts();
            _notify("Provider universes linked", $"Linked Metron #{row.Suggestion.MetronUniverseId} with VerseDB #{row.Suggestion.VerseDbUniverseId}.");
            _openContinuity(continuityId);
        });
    }

    private void DismissProviderUniverseLinkSuggestion(ContinuityUniverseLinkSuggestionRowViewModel row)
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            ContinuityUniverseLinkSuggestionResolver.Dismiss(context, row.Suggestion.MetronUniverseId, row.Suggestion.VerseDbUniverseId);
        }
        catch (Exception ex)
        {
            _notify("Couldn't dismiss universe suggestion", ex.Message);
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            ProviderUniverseLinkSuggestions.Remove(row);
            RaiseCounts();
        });
    }

    [RelayCommand]
    private void CancelMetronCheck() => _metronScanCancellation?.Cancel();

    [RelayCommand]
    private void SelectAllContinuitySuggestions()
    {
        foreach (var row in NewContinuitySuggestions) row.IsSelected = true;
        RaiseCounts();
    }

    [RelayCommand]
    private void ClearContinuitySuggestionSelection()
    {
        foreach (var row in NewContinuitySuggestions) row.IsSelected = false;
        RaiseCounts();
    }

    [RelayCommand]
    private async Task AcceptSelectedContinuitySuggestionsAsync()
    {
        var rows = NewContinuitySuggestions.Where(row => row.IsSelected).ToList();
        if (rows.Count == 0) return;
        var opened = new HashSet<int>();
        try
        {
            await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                using var transaction = context.Database.BeginTransaction();
                foreach (var row in rows) opened.Add(AcceptContinuitySuggestionInContext(context, row.Suggestion));
                transaction.Commit();
            });
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var row in rows) NewContinuitySuggestions.Remove(row);
                RaiseCounts();
                if (opened.Count == 1) _openContinuity(opened.Single());
                else _notify("Continuity suggestions applied", $"Added {rows.Count} series across {opened.Count} continuities.");
            });
        }
        catch (Exception ex) { _notify("Couldn't apply continuity suggestions", ex.Message); }
    }

    [RelayCommand]
    private void DismissSelectedContinuitySuggestions()
    {
        var rows = NewContinuitySuggestions.Where(row => row.IsSelected).ToList();
        if (rows.Count == 0) return;
        using (var context = PaperbunkrDb.CreateContext())
        using (var transaction = context.Database.BeginTransaction())
        {
            foreach (var row in rows) DismissContinuitySuggestionInContext(context, row.Suggestion);
            transaction.Commit();
        }
        Dispatcher.UIThread.Post(() =>
        {
            foreach (var row in rows) NewContinuitySuggestions.Remove(row);
            RaiseCounts();
        });
    }

    internal Task CheckEventIdentityInBackground(int storyEventId) => CheckEventIdentitiesInBackground(new[] { storyEventId });

    private Task CheckEventIdentitiesInBackground(IReadOnlyCollection<int> storyEventIds)
    {
        var sources = CreateIdentitySources();
        return RunIdentityWork(() => StoryEventIdentitySweep.RunAsync(
                () => PaperbunkrDb.CreateContext(), sources, storyEventIds, storyEventIds.Count, null, CancellationToken.None))
            .ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully && t.Result.Merges.Count > 0)
                {
                    var summary = t.Result;
                    Dispatcher.UIThread.Post(() =>
                    {
                        _notify("Duplicate story event merged", summary.MergeDetails);
                        _afterIdentityWork(summary);
                        RefreshPossibleDuplicates();
                    });
                }
            }, TaskScheduler.Default);
    }

    private void MergeDuplicate(StoryEventDuplicateRowViewModel row)
    {
        if (row.Item.EventBId is not int other)
        {
            return;
        }

        int first = row.Item.EventAId;
        Dispatcher.UIThread.Post(() =>
        {
            StoryEventMergeResult result;
            try
            {
                using var context = PaperbunkrDb.CreateContext();
                result = StoryEventMerger.Merge(context, first, other);
            }
            catch (Exception ex)
            {
                _notify("Merge failed", ex.Message);
                RefreshPossibleDuplicates();
                return;
            }

            _notify("Story events merged", $"{result.RemovedName} → {result.SurvivorName}");
            _afterIdentityWork(new StoryEventIdentitySweepSummary(0, 0, 0, new[] { result }, 0, Array.Empty<ComicProvider>()));
            RefreshPossibleDuplicates();
        });
    }

    private void DismissDuplicate(StoryEventDuplicateRowViewModel row)
    {
        if (row.Item.EventBId is not int other)
        {
            return;
        }

        int first = row.Item.EventAId;
        Dispatcher.UIThread.Post(() =>
        {
            using (var context = PaperbunkrDb.CreateContext())
            {
                StoryEventIdentityResolver.Dismiss(context, first, other);
            }

            RefreshPossibleDuplicates();
        });
    }

    private void CheckDuplicateAgain(StoryEventDuplicateRowViewModel row)
    {
        int eventId = row.Item.EventAId;
        Dispatcher.UIThread.Post(async () =>
        {
            using (var context = PaperbunkrDb.CreateContext())
            {
                if (context.StoryEvents.Find(eventId) is { } storyEvent)
                {
                    storyEvent.IdentityConflict = null;
                    storyEvent.IdentityCheckedAt = null;
                    context.SaveChanges();
                }
            }

            RefreshPossibleDuplicates();
            await CheckEventIdentityInBackground(eventId);
            Dispatcher.UIThread.Post(RefreshPossibleDuplicates);
        });
    }

    private void AcceptContinuitySuggestion(ContinuitySuggestionRowViewModel row)
    {
        int continuityId;
        string continuityName;
        using (var context = PaperbunkrDb.CreateContext())
        {
            continuityId = AcceptContinuitySuggestionInContext(context, row.Suggestion);
            var continuity = context.Continuities.Single(c => c.Id == continuityId);
            continuityId = continuity.Id;
            continuityName = continuity.Name;
        }

        _notify("Series added to continuity", $"\"{row.Suggestion.Series.Name}\" added to \"{continuityName}\".");
        Dispatcher.UIThread.Post(() =>
        {
            NewContinuitySuggestions.Remove(row);
            RaiseCounts();
            _openContinuity(continuityId);
        });
    }

    private void DismissContinuitySuggestion(ContinuitySuggestionRowViewModel row)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            DismissContinuitySuggestionInContext(context, row.Suggestion);
        }

        Dispatcher.UIThread.Post(() =>
        {
            NewContinuitySuggestions.Remove(row);
            RaiseCounts();
        });
    }

    private static int AcceptContinuitySuggestionInContext(PaperbunkrDbContext context, ContinuitySuggestion suggestion)
    {
        if (suggestion.MetronUniverseId is int id)
        {
            string providerId = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int? linkedContinuityId = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.Metron, providerId);
            if (linkedContinuityId is null && (context.Continuities.Any(c => c.MetronId == providerId)
                || context.ComicMetadataExternalIds.Any(e => e.EntityKind == ComicMetadataEntityKind.Continuity
                    && e.Provider == ComicProvider.Metron && e.ExternalId == providerId)))
                throw new InvalidOperationException($"Metron universe #{providerId} appears on conflicting continuity records and needs review.");
            var continuity = linkedContinuityId is int existingId
                ? context.Continuities.Single(c => c.Id == existingId)
                : new Continuity
                {
                    Name = suggestion.UniverseLabel,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
            if (continuity.Id == 0)
            {
                context.Continuities.Add(continuity);
                context.SaveChanges();
            }
            if (!ContinuityProviderIdentity.TryAttach(context, continuity, ComicProvider.Metron, providerId))
                throw new InvalidOperationException($"Metron universe #{providerId} is already linked to a different continuity.");
            continuity.Designation ??= suggestion.MetronDesignation;
            continuity.Publisher ??= suggestion.MetronPublisher;
            context.SaveChanges();
            ContinuityResolver.AddSeriesToContinuity(context, suggestion.Series.Id, continuity.Id);
            context.SaveChanges();
            return continuity.Id;
        }

        Continuity? nonMetronContinuity = context.Continuities.AsEnumerable()
            .FirstOrDefault(c => string.Equals(c.Name, suggestion.UniverseLabel, StringComparison.OrdinalIgnoreCase));
        nonMetronContinuity ??= ContinuityResolver.GetOrCreate(context, suggestion.UniverseLabel);
        if (suggestion.MetronUniverseId is null)
        {
            nonMetronContinuity.WikidataId ??= suggestion.WikidataQid;
            nonMetronContinuity.FandomKey ??= suggestion.FandomKey;
            nonMetronContinuity.Description ??= suggestion.UniverseDescription;
        }
        context.SaveChanges();
        ContinuityResolver.AddSeriesToContinuity(context, suggestion.Series.Id, nonMetronContinuity.Id);
        nonMetronContinuity.Publisher ??= ContinuityResolver.InferPublisher(context, nonMetronContinuity.Id);
        context.SaveChanges();
        return nonMetronContinuity.Id;
    }

    private static void DismissContinuitySuggestionInContext(PaperbunkrDbContext context, ContinuitySuggestion suggestion)
    {
        if (suggestion.MetronUniverseId is int metronId) ContinuityMetronSuggestionResolver.Dismiss(context, suggestion.Series.Id, metronId);
        else if (suggestion.WikidataQid is string qid) ContinuityWikidataMatchResolver.Dismiss(context, suggestion.Series.Id, qid);
        else if (suggestion.FandomKey is string key) ContinuityWikidataMatchResolver.DismissFandom(context, suggestion.Series.Id, key);
    }
}
