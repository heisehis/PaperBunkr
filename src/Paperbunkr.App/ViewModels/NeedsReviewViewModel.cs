using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public partial class NeedsReviewViewModel : ViewModelBase
{
    private readonly Action<int> _onOpenSeriesDetail;

    public NeedsReviewViewModel(Action<int> onOpenSeriesDetail, bool loadOnConstruction = true)
    {
        _onOpenSeriesDetail = onOpenSeriesDetail;
        ContentTypeItems = new ObservableCollection<SeriesReviewItem>();
        AutoClassifiedItems = new ObservableCollection<SeriesReviewItem>();
        AcceptAllHighConfidenceConfirm = new TwoStepConfirm(AcceptAllHighConfidence, "Accept all high confidence", "Confirm accept all?");
        SeriesConflicts = new ObservableCollection<SeriesConflictRowViewModel>();
        PendingProposalGroups = new ObservableCollection<ProposalGroupViewModel>();
        AppliedProposalGroups = new ObservableCollection<ProposalGroupViewModel>();
        DuplicateGroupItems = new ObservableCollection<DuplicateGroupRowViewModel>();
        AdPageGroupItems = new ObservableCollection<AdPageGroupRowViewModel>();

        AcceptAllProposalsConfirm = new TwoStepConfirm(() => AcceptProposals(MetadataProposalStatus.Pending, null), "Accept All", "Confirm accept all?");
        RejectAllProposalsConfirm = new TwoStepConfirm(() => RejectProposals(MetadataProposalStatus.Pending, null), "Reject All", "Confirm reject all?");
        AcceptAllAdPagesConfirm = new TwoStepConfirm(() => ResolveAllAdPages(accept: true), "Accept All", "Confirm accept all?");
        RejectAllAdPagesConfirm = new TwoStepConfirm(() => ResolveAllAdPages(accept: false), "Reject All", "Confirm reject all?");
        RejectAllAppliedConfirm = new TwoStepConfirm(() => RejectProposals(MetadataProposalStatus.Accepted, null), "Reject All Applied", "Confirm reject all?");

        if (loadOnConstruction)
        {
            Refresh();
        }
    }

    public enum Queue
    {
        ContentType,
        SeriesConflicts,
        Proposals,
        Duplicates,
        AdPages,
    }

    private int _refreshTicket;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreCountsLoading), nameof(PendingCountLabel), nameof(DuplicateCountLabel), nameof(ConflictCountLabel),
        nameof(ContentTypeCountLabel), nameof(AdPageCountLabel), nameof(ProposalSummaryLabel))]
    private bool _hasLoaded;

    public bool AreCountsLoading => !HasLoaded;

    private string CountLabel(int count) => HasLoaded ? count.ToString("N0") : "…";

    public string PendingCountLabel => CountLabel(PendingCount);

    public string DuplicateCountLabel => CountLabel(DuplicateGroupItems.Count);

    public string ConflictCountLabel => CountLabel(SeriesConflicts.Count);

    public string ContentTypeCountLabel => CountLabel(ContentTypeItems.Count);

    public string AdPageCountLabel => CountLabel(AdPageGroupItems.Sum(g => g.Pages.Count));

    public TwoStepConfirm AcceptAllProposalsConfirm { get; }

    public TwoStepConfirm RejectAllProposalsConfirm { get; }

    public TwoStepConfirm RejectAllAppliedConfirm { get; }

    public TwoStepConfirm AcceptAllAdPagesConfirm { get; }

    public TwoStepConfirm RejectAllAdPagesConfirm { get; }

    public ObservableCollection<SeriesReviewItem> ContentTypeItems { get; }

    public ObservableCollection<SeriesReviewItem> AutoClassifiedItems { get; }

    public bool HasAutoClassifiedItems => AutoClassifiedItems.Count > 0;

    public string AutoClassifiedCountLabel => AutoClassifiedItems.Count == 1 ? "1 series" : $"{AutoClassifiedItems.Count:N0} series";

    [ObservableProperty]
    private bool _isAutoClassifiedOpen;

    [RelayCommand]
    private void ToggleAutoClassifiedOpen() => IsAutoClassifiedOpen = !IsAutoClassifiedOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasContentTypeSummary))]
    private string _contentTypeSummary = string.Empty;

    public bool HasContentTypeSummary => !string.IsNullOrEmpty(ContentTypeSummary);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHighConfidenceItems))]
    private int _highConfidenceCount;

    public bool HasHighConfidenceItems => HighConfidenceCount > 0;

    public TwoStepConfirm AcceptAllHighConfidenceConfirm { get; }

    public ObservableCollection<SeriesConflictRowViewModel> SeriesConflicts { get; }

    public ObservableCollection<ProposalGroupViewModel> PendingProposalGroups { get; }

    public int PendingProposalCount => PendingProposalGroups.Sum(g => g.Count);

    public ObservableCollection<ProposalGroupViewModel> AppliedProposalGroups { get; }

    public int AppliedProposalCount => AppliedProposalGroups.Sum(g => g.Count);

    public string AppliedProposalCountLabel => AppliedProposalCount == 1 ? "1 proposal" : $"{AppliedProposalCount:N0} proposals";

    public ObservableCollection<DuplicateGroupRowViewModel> DuplicateGroupItems { get; }

    public ObservableCollection<AdPageGroupRowViewModel> AdPageGroupItems { get; }

    public bool HasContentTypeItems => ContentTypeItems.Count > 0;

    public bool HasSeriesConflictItems => SeriesConflicts.Count > 0;

    public bool HasPendingProposalItems => PendingProposalGroups.Count > 0;

    public bool HasAnyProposalItems => HasPendingProposalItems || HasAppliedProposalItems;

    public string ProposalSummaryLabel => HasLoaded ? $"{PendingProposalCount:N0} pending · {AppliedProposalCount:N0} applied" : "…";

    public string PendingProposalCountLabel => PendingProposalCount == 1 ? "1 proposal" : $"{PendingProposalCount:N0} proposals";

    public bool HasAppliedProposalItems => AppliedProposalGroups.Count > 0;

    public bool HasDuplicateFileItems => DuplicateGroupItems.Count > 0;

    public bool HasAdPageItems => AdPageGroupItems.Count > 0;

    public bool HasPendingItems => PendingCount > 0;

    public int PendingCount =>
        ContentTypeItems.Count
        + SeriesConflicts.Count
        + PendingProposalCount
        + DuplicateGroupItems.Count
        + AdPageGroupItems.Sum(g => g.Pages.Count);

    [ObservableProperty]
    private bool _isAppliedProposalsExpanded;

    [RelayCommand]
    private void ToggleAppliedProposalsExpanded() => IsAppliedProposalsExpanded = !IsAppliedProposalsExpanded;

    private void NotifyCountsChanged()
    {
        OnPropertyChanged(nameof(HasContentTypeItems));
        OnPropertyChanged(nameof(HasSeriesConflictItems));
        OnPropertyChanged(nameof(HasPendingProposalItems));
        OnPropertyChanged(nameof(HasThresholdAccept));
        OnPropertyChanged(nameof(PendingProposalCount));
        OnPropertyChanged(nameof(PendingProposalCountLabel));
        OnPropertyChanged(nameof(HasAppliedProposalItems));
        OnPropertyChanged(nameof(AppliedProposalCount));
        OnPropertyChanged(nameof(AppliedProposalCountLabel));
        OnPropertyChanged(nameof(HasDuplicateFileItems));
        OnPropertyChanged(nameof(HasAdPageItems));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(HasPendingItems));
        OnPropertyChanged(nameof(PendingCountLabel));
        OnPropertyChanged(nameof(DuplicateCountLabel));
        OnPropertyChanged(nameof(ConflictCountLabel));
        OnPropertyChanged(nameof(ContentTypeCountLabel));
        OnPropertyChanged(nameof(HasAutoClassifiedItems));
        OnPropertyChanged(nameof(AutoClassifiedCountLabel));
        OnPropertyChanged(nameof(AdPageCountLabel));
        OnPropertyChanged(nameof(HasAnyProposalItems));
        OnPropertyChanged(nameof(ProposalSummaryLabel));
    }

    [RelayCommand]
    private void OpenSeriesDetail(SeriesReviewItem? item)
    {
        if (item is not null)
        {
            _onOpenSeriesDetail(item.SeriesId);
        }
    }

    [RelayCommand]
    private void KeepAllSeparate() => SeriesConflictRowViewModel.ApplyBulkAction(SeriesConflicts, ConflictBulkAction.KeepAllSeparate);

    [RelayCommand]
    private void MergeAllAboveNinety() => SeriesConflictRowViewModel.ApplyBulkAction(SeriesConflicts, ConflictBulkAction.MergeAboveNinetyPercent);

    [RelayCommand]
    private void KeepLargestInAllGroups()
    {
        foreach (var group in DuplicateGroupItems.ToList())
        {
            ApplyResolveDuplicateGroup(group);
        }

        Refresh(Queue.Duplicates);
    }

    [RelayCommand]
    private void DismissAllDuplicateGroups()
    {
        var issueIds = DuplicateGroupItems.SelectMany(g => g.IssueIds).ToList();
        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (var issue in context.Issues.Where(i => issueIds.Contains(i.Id)))
            {
                issue.DuplicateAcknowledged = true;
            }

            context.SaveChanges();
        }

        Refresh(Queue.Duplicates);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDuplicateStatusMessage))]
    private string? _duplicateStatusMessage;

    public bool HasDuplicateStatusMessage => !string.IsNullOrEmpty(DuplicateStatusMessage);

    [RelayCommand]
    private void MergeSamePathEntries()
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            DuplicateStatusMessage = SamePathEntryMerger.Merge(context).ToString();
        }

        Refresh(Queue.Duplicates);
    }

    public void Refresh() => RefreshCore(null);

    public void Refresh(Queue queue) => RefreshCore(queue);

    private void RefreshCore(Queue? only)
    {
        Interlocked.Increment(ref _refreshTicket);
        List<Action> applies;
        using (var context = PaperbunkrDb.CreateContext())
        {
            applies = Load(context, only);
        }

        Apply(applies);

        IsRefreshing = false;
    }

    public async Task RefreshAsync()
    {
        if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(RefreshAsync);
            return;
        }

        int ticket = Interlocked.Increment(ref _refreshTicket);
        IsRefreshing = true;
        try
        {
            var applies = await Task.Run(() =>
            {
                using var context = PaperbunkrDb.CreateContext();
                return Load(context, null);
            });

            if (ticket == Volatile.Read(ref _refreshTicket))
            {
                Apply(applies);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Needs Review refresh failed, keeping the previous result: {ex}");
        }
        finally
        {
            if (ticket == Volatile.Read(ref _refreshTicket))
            {
                IsRefreshing = false;
            }
        }
    }

    private List<Action> Load(PaperbunkrDbContext context, Queue? only)
    {
        var applies = new List<Action>();
        if (only is null or Queue.ContentType)
        {
            applies.Add(LoadContentTypeItems(context));
        }

        if (only is null or Queue.SeriesConflicts)
        {
            applies.Add(LoadSeriesConflicts(context));
        }

        if (only is null or Queue.Proposals)
        {
            applies.Add(LoadMetadataProposalGroups(context));
        }

        if (only is null or Queue.Duplicates)
        {
            applies.Add(LoadDuplicateFileItems(context));
        }

        if (only is null or Queue.AdPages)
        {
            applies.Add(LoadAdPageItems(context));
        }

        return applies;
    }

    private void Apply(List<Action> applies)
    {
        foreach (var apply in applies)
        {
            apply();
        }

        HasLoaded = true;
        NotifyCountsChanged();
    }

    private Action LoadAdPageItems(PaperbunkrDbContext context)
    {
        var groupRows = new List<(AdPageGroupRowViewModel Row, string? SourcePath, int SourcePage)>();

        var proposals = context.AdPageProposals
            .Include(p => p.Issue).ThenInclude(i => i!.Series)
            .Include(p => p.MatchedAdHash)
            .Where(p => p.Status == AdPageProposalStatus.Pending)
            .OrderBy(p => p.MatchedAdHashId).ThenBy(p => p.Issue!.Series!.Name).ThenBy(p => p.IssueId).ThenBy(p => p.PageNumber)
            .ToList();

        foreach (var group in proposals.GroupBy(p => p.MatchedAdHashId))
        {
            var ad = group.First().MatchedAdHash;
            string? sourcePath = null;
            string sourceLabel = "Ad from a removed issue";
            if (ad?.SourceIssueId is int sourceIssueId && ad.SourcePageNumber is int sourcePage)
            {
                var source = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == sourceIssueId);
                if (source is not null)
                {
                    sourcePath = source.FilePath;
                    sourceLabel = $"{source.Series?.Name ?? "Unknown"} #{source.EffectiveNumber() ?? "?"} · page {sourcePage + 1}";
                }
            }

            var pages = group.Select(p => new AdPageProposalRowViewModel(
                p.Id,
                p.IssueId,
                p.PageNumber,
                $"{p.Issue?.Series?.Name ?? "Unknown"} #{p.Issue?.EffectiveNumber() ?? "?"} · page {p.PageNumber + 1}",
                p.Distance,
                onAccept: r => ResolveAdPage(r.ProposalId, accept: true),
                onReject: r => ResolveAdPage(r.ProposalId, accept: false))).ToList();

            var groupRow = new AdPageGroupRowViewModel(
                group.Key,
                sourceLabel,
                pages,
                onAcceptAll: g => ResolveAdPages(g.ProposalIds, accept: true),
                onRejectAll: g => ResolveAdPages(g.ProposalIds, accept: false));
            groupRows.Add((groupRow, sourcePath, ad?.SourcePageNumber ?? 0));
        }

        return () =>
        {
            AdPageGroupItems.Clear();
            foreach (var (row, sourcePath, sourcePage) in groupRows)
            {
                AdPageGroupItems.Add(row);
                LoadAdThumbnail(row, sourcePath, sourcePage);
            }
        };
    }

    private static void LoadAdThumbnail(AdPageGroupRowViewModel row, string? sourcePath, int sourcePage)
    {
        if (string.IsNullOrEmpty(sourcePath))
        {
            return;
        }

        _ = Task.Run(() =>
        {
            var bitmap = Paperbunkr.App.Services.AdDetection.AdPageThumbnailLoader.Load(sourcePath, sourcePage);
            if (bitmap is not null)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => row.Thumbnail = bitmap);
            }
        });
    }

    private void ResolveAdPage(int proposalId, bool accept) => ResolveAdPages(new[] { proposalId }, accept);

    private void ResolveAllAdPages(bool accept) => ResolveAdPages(AdPageGroupItems.SelectMany(g => g.ProposalIds).ToList(), accept);

    private void ResolveAdPages(IReadOnlyList<int> proposalIds, bool accept)
    {
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (accept)
            {
                AdPageProposalResolver.AcceptAll(context, proposalIds);
            }
            else
            {
                AdPageProposalResolver.RejectAll(context, proposalIds);
            }
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() => Refresh(Queue.AdPages));
    }

    private Action LoadContentTypeItems(PaperbunkrDbContext context)
    {
        var rows = context.Series.AsNoTracking()
            .Where(s => !s.ContentTypeLocked && s.RemoteSourceId == null && s.ContentTypeCheck != ContentTypeCheck.Skipped && s.Issues.Any()
                && (s.ContentType == ContentType.Unknown || s.ContentTypeSuggestion != null))
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.ContentType,
                s.ContentTypeSource,
                s.ContentTypeSuggestion,
                s.ContentTypeConfidence,
                s.ContentTypeEvidence,
                s.ContentTypeCheck,
                s.GcdSeriesId,
                s.CoverIssueId,
            })
            .ToList();

        var rowIds = rows.Select(r => r.Id).ToList();
        var firstIssueIds = context.Issues.AsNoTracking()
            .Where(i => rowIds.Contains(i.SeriesId))
            .GroupBy(i => i.SeriesId)
            .Select(g => new { SeriesId = g.Key, First = g.Min(i => i.Id) })
            .ToDictionary(x => x.SeriesId, x => x.First);
        var publishersBySeries = context.Issues.AsNoTracking()
            .Where(i => rowIds.Contains(i.SeriesId))
            .Select(i => new { i.SeriesId, i.Publisher })
            .Distinct()
            .ToList()
            .GroupBy(x => x.SeriesId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Publisher).ToList());
        var scrapedSeries = context.Issues.AsNoTracking()
            .Where(i => rowIds.Contains(i.SeriesId) && i.MetadataSource != null)
            .Select(i => i.SeriesId)
            .Distinct()
            .ToHashSet();

        int skipped = 0, noMatch = 0;
        var items = new List<SeriesReviewItem>();
        foreach (var row in rows)
        {
            var evidence = ContentTypeEvidence.Deserialize(row.ContentTypeEvidence);
            string? skipReason = row.ContentTypeSuggestion is null
                ? ContentTypeClassificationService.SkipReason(row.GcdSeriesId, row.ContentTypeSource, row.ContentType,
                    publishersBySeries.GetValueOrDefault(row.Id) ?? new List<string?>(), scrapedSeries.Contains(row.Id))
                : null;
            if (skipReason is not null)
            {
                skipped++;
            }

            if (row.ContentTypeCheck == ContentTypeCheck.NoMatch && row.ContentTypeSuggestion is null)
            {
                noMatch++;
            }

            items.Add(BuildContentTypeItem(row.Id, row.Name, row.CoverIssueId ?? firstIssueIds.GetValueOrDefault(row.Id), row.ContentType, row.ContentTypeSuggestion,
                row.ContentTypeConfidence, evidence, StatusFor(row.ContentTypeSuggestion, row.ContentTypeCheck, skipReason), autoClassified: false));
        }

        items = items
            .OrderByDescending(i => i.HasSuggestion)
            .ThenBy(i => i.IsConflict)
            .ThenByDescending(i => i.Confidence ?? 0)
            .ThenBy(i => i.SeriesName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var cutoff = DateTime.UtcNow.AddDays(-30);
        var autoRows = context.Series.AsNoTracking()
            .Where(s => s.ContentTypeSource == ContentTypeSource.Provider && !s.ContentTypeLocked && s.PreviousContentType != null
                && s.ContentTypeAutoAppliedUtc != null && s.ContentTypeAutoAppliedUtc >= cutoff)
            .OrderByDescending(s => s.ContentTypeAutoAppliedUtc)
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.ContentType,
                s.PreviousContentType,
                s.ContentTypeConfidence,
                s.ContentTypeEvidence,
                s.CoverIssueId,
            })
            .ToList();
        var autoIds = autoRows.Select(r => r.Id).ToList();
        var autoFirstIssueIds = context.Issues.AsNoTracking()
            .Where(i => autoIds.Contains(i.SeriesId))
            .GroupBy(i => i.SeriesId)
            .Select(g => new { SeriesId = g.Key, First = g.Min(i => i.Id) })
            .ToDictionary(x => x.SeriesId, x => x.First);
        var autoItems = autoRows
            .Select(r => BuildContentTypeItem(r.Id, r.Name, r.CoverIssueId ?? autoFirstIssueIds.GetValueOrDefault(r.Id), r.PreviousContentType ?? ContentType.Unknown, r.ContentType,
                r.ContentTypeConfidence, ContentTypeEvidence.Deserialize(r.ContentTypeEvidence), string.Empty, autoClassified: true))
            .ToList();

        var summaryParts = new List<string>();
        if (skipped > 0)
        {
            summaryParts.Add($"{skipped:N0} not looked up (Western evidence)");
        }

        if (noMatch > 0)
        {
            summaryParts.Add($"{noMatch:N0} with no tracker match");
        }

        string summary = string.Join(" · ", summaryParts);
        int highConfidence = items.Count(i => i.IsHighConfidence);

        return () =>
        {
            ContentTypeItems.Clear();
            foreach (var item in items)
            {
                ContentTypeItems.Add(item);
            }

            AutoClassifiedItems.Clear();
            foreach (var item in autoItems)
            {
                AutoClassifiedItems.Add(item);
            }

            ContentTypeSummary = summary;
            HighConfidenceCount = highConfidence;
        };
    }

    private static string StatusFor(ContentType? suggestion, ContentTypeCheck check, string? skipReason) =>
        suggestion is not null ? string.Empty
        : skipReason is not null ? $"Not looked up: {skipReason.ToLowerInvariant()}"
        : check == ContentTypeCheck.NoMatch ? "No match on the tracker sites"
        : "Not looked up yet";

    private static SeriesReviewItem BuildContentTypeItem(int id, string name, int? coverIssueId, ContentType current, ContentType? suggestion,
        double? confidence, IReadOnlyList<ContentTypeEvidenceItem> evidence, string status, bool autoClassified)
    {
        var typed = evidence.Where(e => e.Type is not null).ToList();
        bool conflict = typed.Select(e => e.Type).Distinct().Count() > 1;
        bool high = !autoClassified && suggestion is not null && !conflict
            && typed.Any(e => e.Type == suggestion && !e.QueueOnly && e.Score >= TitleMatchScorer.AutoThreshold);

        var chips = evidence.Select(e => new ContentTypeEvidenceChip(
            $"{e.Provider}: {(string.IsNullOrWhiteSpace(e.Raw) ? e.Type?.ToString() ?? "no type" : e.Raw)}",
            $"Matched \"{e.MatchedTitle}\" ({e.Score:P0}){(e.Type is null ? ", which says nothing about its type" : $" - reads as {e.Type}")}{(e.QueueOnly ? " (a weak signal, never applied on its own)" : string.Empty)}"))
            .ToList();

        return new SeriesReviewItem
        {
            SeriesId = id,
            SeriesName = name,
            CoverIssueId = coverIssueId,
            CurrentLabel = current.ToString(),
            Suggestion = suggestion,
            Confidence = suggestion is null ? null : confidence,
            IsConflict = conflict,
            IsHighConfidence = high,
            StatusLabel = status,
            Chips = chips,
            IsAutoClassified = autoClassified,
        };
    }

    private static void EditContentType(int seriesId, Action<Series> edit)
    {
        using var context = PaperbunkrDb.CreateContext();
        var series = context.Series.Find(seriesId);
        if (series is not null)
        {
            edit(series);
            context.SaveChanges();
        }
    }

    private void RefreshContentTypeSoon() => Avalonia.Threading.Dispatcher.UIThread.Post(() => Refresh(Queue.ContentType));

    [RelayCommand]
    private void AcceptContentType(SeriesReviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        EditContentType(item.SeriesId, s => SeriesContentTypeEditor.AcceptSuggestion(s));
        RefreshContentTypeSoon();
    }

    [RelayCommand]
    private void KeepContentType(SeriesReviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        EditContentType(item.SeriesId, SeriesContentTypeEditor.Keep);
        RefreshContentTypeSoon();
    }

    [RelayCommand]
    private void SkipContentType(SeriesReviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        EditContentType(item.SeriesId, s => SeriesContentTypeEditor.Skip(s, DateTime.UtcNow));
        RefreshContentTypeSoon();
    }

    private void ChangeContentType(SeriesReviewItem? item, ContentType type)
    {
        if (item is null)
        {
            return;
        }

        EditContentType(item.SeriesId, s => SeriesContentTypeEditor.SetManual(s, type));
        RefreshContentTypeSoon();
    }

    [RelayCommand] private void ChangeContentTypeToComic(SeriesReviewItem? item) => ChangeContentType(item, ContentType.Comic);

    [RelayCommand] private void ChangeContentTypeToManga(SeriesReviewItem? item) => ChangeContentType(item, ContentType.Manga);

    [RelayCommand] private void ChangeContentTypeToManhwa(SeriesReviewItem? item) => ChangeContentType(item, ContentType.Manhwa);

    [RelayCommand] private void ChangeContentTypeToManhua(SeriesReviewItem? item) => ChangeContentType(item, ContentType.Manhua);

    [RelayCommand]
    private void UndoAutoClassified(SeriesReviewItem? item)
    {
        if (item is null)
        {
            return;
        }

        EditContentType(item.SeriesId, s => SeriesContentTypeEditor.Undo(s));
        RefreshContentTypeSoon();
    }

    private void AcceptAllHighConfidence()
    {
        var ids = ContentTypeItems.Where(i => i.IsHighConfidence).Select(i => i.SeriesId).ToList();
        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (var series in context.Series.Where(s => ids.Contains(s.Id)))
            {
                SeriesContentTypeEditor.AcceptSuggestion(series);
            }

            context.SaveChanges();
        }

        RefreshContentTypeSoon();
    }

    private Action LoadDuplicateFileItems(PaperbunkrDbContext context)
    {
        var issues = context.Issues.AsNoTracking()
            .Where(i => !i.IsPlaceholder)
            .Select(i => new Issue
            {
                Id = i.Id,
                SeriesId = i.SeriesId,
                Format = i.Format,
                Count = i.Count,
                Number = i.Number,
                Volume = i.Volume,
                Year = i.Year,
                LanguageISO = i.LanguageISO,
                Month = i.Month,
                Day = i.Day,
                FilePath = i.FilePath,
                FileSize = i.FileSize,
                FileIsMissing = i.FileIsMissing,
                AddedTime = i.AddedTime,
                DuplicateAcknowledged = i.DuplicateAcknowledged,
            })
            .ToList();
        var seriesNames = context.Series.AsNoTracking().Select(s => new { s.Id, s.Name }).ToDictionary(s => s.Id, s => s.Name);

        var rows = SmartListQueryBuilder.BuildDuplicateGroups(issues)
            .Where(g => g.Any(i => !i.DuplicateAcknowledged))
            .Select(members =>
            {
                var first = members[0];
                string label = $"{seriesNames.GetValueOrDefault(first.SeriesId) ?? "Unknown"} #{first.EffectiveNumber()} · {members.Count} copies";
                return new DuplicateGroupRowViewModel(label, members, onResolve: ResolveDuplicateGroup, onDismiss: DismissDuplicateGroup, onResolveKeepFiles: ResolveDuplicateGroupKeepFiles, onCompare: CompareDuplicateGroup);
            })
            .ToList();

        return () =>
        {
            DuplicateGroupItems.Clear();
            foreach (var row in rows)
            {
                DuplicateGroupItems.Add(row);
            }
        };
    }

    private void ResolveDuplicateGroup(DuplicateGroupRowViewModel group)
    {
        ApplyResolveDuplicateGroup(group);
        Refresh(Queue.Duplicates);
    }

    private void ResolveDuplicateGroupKeepFiles(DuplicateGroupRowViewModel group)
    {
        ApplyResolveDuplicateGroup(group, deleteFile: false);
        Refresh(Queue.Duplicates);
    }

    private void ApplyResolveDuplicateGroup(DuplicateGroupRowViewModel group, bool deleteFile = true) =>
        DuplicateGroupResolver.RemoveIssues(group.NonKeptIssueIds, deleteFile);

    private void DismissDuplicateGroup(DuplicateGroupRowViewModel group)
    {
        DuplicateGroupResolver.Acknowledge(group.IssueIds);
        Refresh(Queue.Duplicates);
    }

    public event Action<int, IReadOnlyList<int>>? CompareRequested;

    private void CompareDuplicateGroup(DuplicateGroupRowViewModel group)
    {
        int keep = group.Candidates.FirstOrDefault(c => c.IsKeep)?.IssueId ?? group.IssueIds[0];
        var others = group.IssueIds.Where(id => id != keep).ToList();
        if (others.Count > 0)
        {
            CompareRequested?.Invoke(keep, others);
        }
    }

    private Action LoadSeriesConflicts(PaperbunkrDbContext outerContext)
    {
        var pending = outerContext.SeriesConflicts.AsNoTracking()
            .Where(c => c.Status == SeriesConflictStatus.Pending)
            .OrderByDescending(c => c.DetectedAt)
            .ToList();

        var rows = pending.Select(conflict =>
        {
            int conflictId = conflict.Id;
            return new SeriesConflictRowViewModel(
                conflict.IncomingName,
                conflict.MatchedName,
                conflict.Similarity,
                onMerge: _ => ResolveConflict(conflictId, merge: true),
                onKeepSeparate: _ => ResolveConflict(conflictId, merge: false));
        }).ToList();

        return () =>
        {
            SeriesConflicts.Clear();
            foreach (var row in rows)
            {
                SeriesConflicts.Add(row);
            }
        };
    }

    private void ResolveConflict(int conflictId, bool merge)
    {
        using var context = PaperbunkrDb.CreateContext();
        var conflict = context.SeriesConflicts
            .Include(c => c.ExistingSeries).ThenInclude(s => s!.Issues).ThenInclude(i => i.MetadataProposals)
            .Include(c => c.SeriesA).ThenInclude(s => s!.Issues).ThenInclude(i => i.MetadataProposals)
            .Include(c => c.SeriesB).ThenInclude(s => s!.Issues).ThenInclude(i => i.MetadataProposals)
            .FirstOrDefault(c => c.Id == conflictId);
        if (conflict is null)
        {
            return;
        }

        if (!merge)
        {
            conflict.Status = SeriesConflictStatus.KeptSeparate;
            context.SaveChanges();
            return;
        }

        var involvedSeriesIds = new[] { conflict.ExistingSeriesId, conflict.SeriesAId, conflict.SeriesBId }
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        var identityBefore = ReadingListHealingCoordinator.Capture(context,
            context.Issues.Where(i => involvedSeriesIds.Contains(i.SeriesId)).Select(i => i.Id).ToList(), includeSeriesIssues: true);

        Series? target = conflict.ExistingSeries ?? conflict.SeriesA;
        Series? source = conflict.ExistingSeries is not null ? conflict.SeriesA : conflict.SeriesB;

        if (target is not null && source is not null && target.Id != source.Id)
        {
            SeriesMergeHelper.MergeInto(context, source, target);
        }

        conflict.Status = SeriesConflictStatus.Merged;
        context.SaveChanges();
        var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
        var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
        ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(PaperbunkrDb.CreateContext, changed));
    }

    private Action LoadMetadataProposalGroups(PaperbunkrDbContext context)
    {
        var pending = LoadProposalGroups(context, MetadataProposalStatus.Pending);
        var applied = LoadProposalGroups(context, MetadataProposalStatus.Accepted);
        var settings = context.GetOrCreateAppSettings();
        var policy = settings.MetadataResolutionPolicy;
        decimal minConfidence = settings.AutoApplyMinConfidence;

        return () =>
        {
            ApplyAutoApplySettings(policy, minConfidence);

            PendingProposalGroups.Clear();
            foreach (var group in pending)
            {
                PendingProposalGroups.Add(group);
            }

            AppliedProposalGroups.Clear();
            foreach (var group in applied)
            {
                AppliedProposalGroups.Add(group);
            }
        };
    }

    private List<ProposalGroupViewModel> LoadProposalGroups(PaperbunkrDbContext context, MetadataProposalStatus status)
    {
        var groups = ProposalsIn(context, status, null)
            .GroupBy(p => new { p.Field, p.Source, p.ProviderKey })
            .Select(g => new { g.Key.Field, g.Key.Source, g.Key.ProviderKey, Count = g.Count() })
            .ToList();

        return groups
            .OrderByDescending(g => g.Count).ThenBy(g => g.Field).ThenBy(g => g.Source)
            .Select(g => new ProposalGroupViewModel(
                status,
                g.Field,
                g.Source,
                g.ProviderKey,
                g.Count,
                loadRows: LoadProposalGroupRows,
                onAcceptAll: group => AcceptProposals(group.Status, group),
                onRejectAll: group => RejectProposals(group.Status, group)))
            .ToList();
    }

    private static IQueryable<MetadataProposal> ProposalsIn(PaperbunkrDbContext context, MetadataProposalStatus status, ProposalGroupViewModel? group)
    {
        IQueryable<MetadataProposal> query = status == MetadataProposalStatus.Pending
            ? context.MetadataProposals.Where(p => p.Status == MetadataProposalStatus.Pending)
            : context.MetadataProposals.Where(p => p.Status == MetadataProposalStatus.Accepted && p.ReviewedAt == null);
        if (group is not null)
        {
            var field = group.Field;
            var source = group.Source;
            var provider = group.Provider;
            query = query.Where(p => p.Field == field && p.Source == source && p.ProviderKey == provider);
        }

        return query;
    }

    private IReadOnlyList<MetadataProposalRowViewModel> LoadProposalGroupRows(ProposalGroupViewModel group)
    {
        using var context = PaperbunkrDb.CreateContext();
        var proposals = ProposalsIn(context, group.Status, group)
            .Include(p => p.Issue).ThenInclude(i => i!.Series)
            .Include(p => p.Series)
            .OrderByDescending(p => p.CreatedAt)
            .Take(ProposalGroupViewModel.RowLimit)
            .ToList();
        bool isApplied = group.Status != MetadataProposalStatus.Pending;
        return proposals.Select(p => CreateProposalRow(p, isApplied, group)).ToList();
    }

    private MetadataProposalRowViewModel CreateProposalRow(MetadataProposal proposal, bool isApplied, ProposalGroupViewModel? group)
    {
        int proposalId = proposal.Id;
        string label = proposal.SeriesId is not null
            ? proposal.Series?.Name ?? "Unknown"
            : $"{proposal.Issue?.Series?.Name ?? "Unknown"} #{proposal.Issue?.EffectiveNumber() ?? "?"}";
        return new MetadataProposalRowViewModel(
            label,
            proposal.Field.ToString(),
            proposal.CurrentValue,
            proposal.ProposedValue,
            proposal.Source.ToString(),
            isAlreadyAccepted: isApplied,
            onAccept: _ =>
            {
                ResolveProposal(proposalId, accept: true);
                group?.NotifyRowResolved();
                NotifyProposalCountsChanged();
            },
            onReject: _ =>
            {
                ResolveProposal(proposalId, accept: false);
                group?.NotifyRowResolved();
                NotifyProposalCountsChanged();
            });
    }

    private void NotifyProposalCountsChanged()
    {
        OnPropertyChanged(nameof(HasPendingProposalItems));
        OnPropertyChanged(nameof(HasThresholdAccept));
        OnPropertyChanged(nameof(PendingProposalCount));
        OnPropertyChanged(nameof(PendingProposalCountLabel));
        OnPropertyChanged(nameof(HasAppliedProposalItems));
        OnPropertyChanged(nameof(AppliedProposalCount));
        OnPropertyChanged(nameof(AppliedProposalCountLabel));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(HasPendingItems));
        OnPropertyChanged(nameof(PendingCountLabel));
        OnPropertyChanged(nameof(HasAnyProposalItems));
        OnPropertyChanged(nameof(ProposalSummaryLabel));
    }

    [RelayCommand]
    private void AcceptAllApplied() => AcceptProposals(MetadataProposalStatus.Accepted, null);

    private void AcceptProposals(MetadataProposalStatus status, ProposalGroupViewModel? group)
    {
        DateTime? now = DateTime.UtcNow;
        var writeTimeIds = new List<int>();
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (status == MetadataProposalStatus.Pending)
            {
                writeTimeIds = ProposalsIn(context, status, group).Where(p => p.Field == MetadataProposalField.Series || p.SeriesId != null).Select(p => p.Id).ToList();
                ProposalsIn(context, status, group)
                    .Where(p => p.Field != MetadataProposalField.Series && p.SeriesId == null)
                    .ExecuteUpdate(s => s
                        .SetProperty(p => p.Status, MetadataProposalStatus.Accepted)
                        .SetProperty(p => p.ResolvedAt, now)
                        .SetProperty(p => p.ReviewedAt, now));
            }
            else
            {
                ProposalsIn(context, status, group).ExecuteUpdate(s => s.SetProperty(p => p.ReviewedAt, now));
            }
        }

        var changedIdentityIssueIds = new HashSet<int>();
        foreach (int id in writeTimeIds)
        {
            changedIdentityIssueIds.UnionWith(ResolveProposal(id, accept: true, recheck: false));
        }

        if (changedIdentityIssueIds.Count > 0)
        {
            ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(PaperbunkrDb.CreateContext, changedIdentityIssueIds.ToList()));
        }

        FinishProposalBulkAction(status, group);
    }

    private void RejectProposals(MetadataProposalStatus status, ProposalGroupViewModel? group)
    {
        DateTime? now = DateTime.UtcNow;
        List<int> writeTimeIds;
        using (var context = PaperbunkrDb.CreateContext())
        {
            writeTimeIds = ProposalsIn(context, status, group).Where(p => p.SeriesId != null).Select(p => p.Id).ToList();
            ProposalsIn(context, status, group)
                .Where(p => p.SeriesId == null)
                .ExecuteUpdate(s => s.SetProperty(p => p.Status, MetadataProposalStatus.Rejected).SetProperty(p => p.ResolvedAt, now));
        }

        foreach (int id in writeTimeIds)
        {
            ResolveProposal(id, accept: false);
        }

        FinishProposalBulkAction(status, group);
    }

    private void FinishProposalBulkAction(MetadataProposalStatus status, ProposalGroupViewModel? group)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (group is null)
            {
                Refresh(Queue.Proposals);
                return;
            }

            (status == MetadataProposalStatus.Pending ? PendingProposalGroups : AppliedProposalGroups).Remove(group);
            NotifyProposalCountsChanged();
        });
    }

    private IReadOnlyList<int> ResolveProposal(int proposalId, bool accept, bool recheck = true)
    {
        using var context = PaperbunkrDb.CreateContext();
        var proposal = context.MetadataProposals.Find(proposalId);
        if (proposal is null)
        {
            return Array.Empty<int>();
        }

        var identityBefore = proposal.Field == MetadataProposalField.Series
            && proposal.IssueId is int proposalIssueId
            ? ReadingListHealingCoordinator.Capture(context, [proposalIssueId])
            : new Dictionary<int, ReadingListIssueIdentity>();

        if (accept && proposal.Status == MetadataProposalStatus.Accepted)
        {
            proposal.ReviewedAt = DateTime.UtcNow;
            context.SaveChanges();
            return Array.Empty<int>();
        }

        bool wasApplied = proposal.Status == MetadataProposalStatus.Accepted;

        proposal.Status = accept ? MetadataProposalStatus.Accepted : MetadataProposalStatus.Rejected;
        proposal.ResolvedAt = DateTime.UtcNow;
        if (accept)
        {
            proposal.ReviewedAt = proposal.ResolvedAt;
        }

        context.SaveChanges();

        if (accept && proposal.Field == MetadataProposalField.Series)
        {
            SeriesReassignmentResolver.Apply(context, proposal);
        }

        if (!accept && proposal.SeriesId is not null && wasApplied)
        {
            RevertSeriesField(context, proposal);
        }

        if (accept && proposal.SeriesId is not null && !wasApplied && proposal.Field != MetadataProposalField.Series)
        {
            ApplySeriesField(context, proposal);
        }

        if (identityBefore.Count == 0)
        {
            return Array.Empty<int>();
        }

        var identityAfter = ReadingListHealingCoordinator.Capture(context, identityBefore.Keys);
        var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
        if (recheck && changed.Count > 0)
        {
            ReadingListHealingCoordinator.Report(ReadingListHealingCoordinator.Recheck(PaperbunkrDb.CreateContext, changed));
        }

        return changed;
    }

    private static void ApplySeriesField(PaperbunkrDbContext context, MetadataProposal proposal)
    {
        var series = context.Series.Find(proposal.SeriesId);
        if (series is null)
        {
            return;
        }

        switch (proposal.Field)
        {
            case MetadataProposalField.Summary:
                series.Summary = proposal.ProposedValue;
                break;
            case MetadataProposalField.Genre:
                series.Genre = proposal.ProposedValue;
                break;
            case MetadataProposalField.Creator:
                series.Creator = proposal.ProposedValue;
                break;
            case MetadataProposalField.Status:
                if (Enum.TryParse<SeriesStatus>(proposal.ProposedValue, out var status))
                {
                    series.Status = status;
                }

                break;
            case MetadataProposalField.Medium:
                series.Medium = proposal.ProposedValue;
                break;
            case MetadataProposalField.Format:
                series.Format = proposal.ProposedValue;
                break;
            case MetadataProposalField.PublicationType:
                series.PublicationType = proposal.ProposedValue;
                break;
            case MetadataProposalField.Publisher:
                series.Publisher = proposal.ProposedValue;
                break;
            case MetadataProposalField.Imprint:
                series.Imprint = proposal.ProposedValue;
                break;
        }

        context.SaveChanges();
    }

    private static void RevertSeriesField(PaperbunkrDbContext context, MetadataProposal proposal)
    {
        var series = context.Series.Find(proposal.SeriesId);
        if (series is null)
        {
            return;
        }

        switch (proposal.Field)
        {
            case MetadataProposalField.Summary:
                series.Summary = proposal.CurrentValue;
                break;
            case MetadataProposalField.Genre:
                series.Genre = proposal.CurrentValue;
                break;
            case MetadataProposalField.Creator:
                series.Creator = proposal.CurrentValue;
                break;
            case MetadataProposalField.Status:
                series.Status = string.IsNullOrEmpty(proposal.CurrentValue)
                    ? SeriesStatus.Unknown
                    : Enum.Parse<SeriesStatus>(proposal.CurrentValue);
                break;
            case MetadataProposalField.Medium:
                series.Medium = proposal.CurrentValue;
                break;
            case MetadataProposalField.Format:
                series.Format = proposal.CurrentValue;
                break;
            case MetadataProposalField.PublicationType:
                series.PublicationType = proposal.CurrentValue;
                break;
            case MetadataProposalField.Publisher:
                series.Publisher = proposal.CurrentValue;
                break;
            case MetadataProposalField.Imprint:
                series.Imprint = proposal.CurrentValue;
                break;
        }

        context.SaveChanges();
    }

}
