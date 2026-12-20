
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ComicVine.Scraping;

public enum ScrapeOutcomeKind { Applied, SkippedByUser, NoMatchFound, Failed }

public enum ScrapePhase { Single, AutoMatching, Reviewing }

public sealed record ScrapeBookOutcome(int IssueId, string BookLabel, ScrapeOutcomeKind Kind, string? Reason);

public sealed record ScrapeBatchResult(IReadOnlyList<ScrapeBookOutcome> Outcomes)
{
    public int Applied => Outcomes.Count(o => o.Kind == ScrapeOutcomeKind.Applied);
    public int SkippedByUser => Outcomes.Count(o => o.Kind == ScrapeOutcomeKind.SkippedByUser);
    public int NoMatchFound => Outcomes.Count(o => o.Kind == ScrapeOutcomeKind.NoMatchFound);
    public int Failed => Outcomes.Count(o => o.Kind == ScrapeOutcomeKind.Failed);
    public int Total => Outcomes.Count;
}

public sealed class ScrapeOrchestrator
{
    internal static HttpClient CoverHttp { get; set; } = new() { Timeout = TimeSpan.FromSeconds(15) };

    internal static TimeSpan? ScrapeDelayOverride { get; set; }

    internal static int DelayInvocationCount { get; set; }

    private IScrapeComicVine _comicVine;
    private ComicVineMatchMemory _matchMemory;
    private readonly ScrapeSettings _settings;
    private readonly Func<ComicProvider, (IScrapeComicVine Source, ComicVineMatchMemory Memory)?>? _providerSwitcher;
    private readonly Func<int, string?>? _getCoverPath;
    private readonly HashSet<int> _metronUniversesRefreshed = new();

    public ScrapeOrchestrator(IScrapeComicVine comicVine, ComicVineMatchMemory matchMemory, ScrapeSettings settings,
        ComicProvider provider = ComicProvider.ComicVine, Func<ComicProvider, (IScrapeComicVine Source, ComicVineMatchMemory Memory)?>? providerSwitcher = null,
        Func<int, string?>? getCoverPath = null)
    {
        _comicVine = comicVine;
        _matchMemory = matchMemory;
        _settings = settings;
        Provider = provider;
        _providerSwitcher = providerSwitcher;
        _getCoverPath = getCoverPath;
    }

    public ComicProvider Provider { get; private set; }

    public string? CurrentBookNumber { get; private set; }

    public ComicFormatKind CurrentBookFormat { get; private set; }

    public Action<ScrapeBookOutcome>? OutcomeRecorded { get; set; }

    public Action<int>? BookDeferred { get; set; }

    private TaskCompletionSource? _resume;

    public bool IsPaused => _resume is not null;

    public void Pause() => Interlocked.CompareExchange(ref _resume, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously), null);

    public void Resume() => Interlocked.Exchange(ref _resume, null)?.TrySetResult();

    private Task WaitWhilePausedAsync(CancellationToken cancellationToken) =>
        _resume is { } gate ? gate.Task.WaitAsync(cancellationToken) : Task.CompletedTask;

    public bool DryRun { get; set; }

    private readonly List<ScrapeProposal> _proposals = new();

    public IReadOnlyList<ScrapeProposal> Proposals => _proposals;

    public string? CurrentBookLabel { get; private set; }

    public Task<IReadOnlyList<int>> ApplyProposalsAsync(IEnumerable<ScrapeProposal> chosen, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken = default) =>
        ApplyProposalsAsync(chosen, createDbContext, excludedFields: null, cancellationToken);

    private IReadOnlySet<string>? _excludedFields;

    public async Task<IReadOnlyList<int>> ApplyProposalsAsync(IEnumerable<ScrapeProposal> chosen, Func<PaperbunkrDbContext> createDbContext,
        IReadOnlyDictionary<int, IReadOnlySet<string>>? excludedFields, CancellationToken cancellationToken = default)
    {
        bool wasDryRun = DryRun;
        DryRun = false;
        var applied = new List<int>();
        try
        {
            foreach (var proposal in chosen)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (proposal.Provider != Provider && !TrySwitchProvider(proposal.Provider))
                {
                    continue;
                }

                _excludedFields = excludedFields is not null && excludedFields.TryGetValue(proposal.IssueId, out var excluded) ? excluded : null;
                await ApplyVolumeAndIssueAsync(new Issue { Id = proposal.IssueId }, proposal.Volume, proposal.Details, createDbContext, cancellationToken).ConfigureAwait(false);
                applied.Add(proposal.IssueId);
            }
        }
        finally
        {
            DryRun = wasDryRun;
            _excludedFields = null;
        }

        return applied;
    }

    public int CurrentIssueId { get; private set; }

    public bool TrySwitchProvider(ComicProvider provider)
    {
        if (provider == Provider)
        {
            return true;
        }

        var next = _providerSwitcher?.Invoke(provider);
        if (next is null)
        {
            return false;
        }

        (_comicVine, _matchMemory) = next.Value;
        Provider = provider;
        _issueSummaryCache.Clear();
        _arcOrder = null;
        return true;
    }

    public delegate Task<RankedSearch> SearchAndRankDelegate(string query, CancellationToken cancellationToken, BookFacts? overrides = null);

    public delegate Task<MatchChoice?> InteractiveMatchDelegate(string bookLabel, string seriesName, RankedSearch ranked, SearchAndRankDelegate search, CancellationToken cancellationToken);

    public delegate Task<ComicVineIssueReviewResult> InteractiveIssueReviewDelegate(
        string bookLabel,
        ComicVineVolumeSearchResult volume,
        IReadOnlyList<ComicVineIssueSummary> issues,
        ComicVineIssueSummary? autoMatched,
        CancellationToken cancellationToken);

    public Task<ScrapeBatchResult> ScrapeAsync(
        IReadOnlyList<Issue> books,
        bool isInteractive,
        Func<string, string, RankedSearch, SearchAndRankDelegate, CancellationToken, Task<ComicVineVolumeSearchResult?>>? interactiveReview,
        Func<PaperbunkrDbContext> createDbContext,
        CancellationToken cancellationToken = default,
        Action<ScrapePhase, int, int, Issue, string>? onProgress = null,
        InteractiveIssueReviewDelegate? interactiveIssueReview = null) =>
        ScrapeWithMatchAsync(
            books,
            isInteractive,
            interactiveReview is null
                ? null
                : async (label, name, ranked, search, ct) => await interactiveReview(label, name, ranked, search, ct).ConfigureAwait(false) is { } volume ? new MatchChoice(volume) : null,
            createDbContext,
            cancellationToken,
            onProgress,
            interactiveIssueReview);

    public async Task<ScrapeBatchResult> ScrapeWithMatchAsync(
        IReadOnlyList<Issue> books,
        bool isInteractive,
        InteractiveMatchDelegate? matchReview,
        Func<PaperbunkrDbContext> createDbContext,
        CancellationToken cancellationToken = default,
        Action<ScrapePhase, int, int, Issue, string>? onProgress = null,
        InteractiveIssueReviewDelegate? interactiveIssueReview = null)
    {
        var outcomes = new List<ScrapeBookOutcome>();

        bool twoPhaseAutoChoose = isInteractive && _settings.AutoChooseTopMatch && matchReview is not null;
        var deferred = new List<Issue>();

        var seriesChoice = new Dictionary<(ComicProvider Provider, int SeriesId, ComicFormatKind Format, string FileTitle), ComicVineVolumeSearchResult>();

        int index = 0;
        foreach (Issue issue in books)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WaitWhilePausedAsync(cancellationToken).ConfigureAwait(false);

            if (index > 0 && (ScrapeDelayOverride is not null || _settings.Speed == ScrapeSpeed.Careful))
            {
                DelayInvocationCount++;
                TimeSpan delay = ScrapeDelayOverride ?? TimeSpan.FromMilliseconds(Math.Clamp(_settings.ScrapeDelayMs, 2000, 3_600_000));
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }

            index++;
            bool deferredThisBook = await ProcessBookAsync(
                issue, books.Count, index, twoPhaseAutoChoose ? ScrapePhase.AutoMatching : ScrapePhase.Single).ConfigureAwait(false);
            if (deferredThisBook)
            {
                deferred.Add(issue);
                BookDeferred?.Invoke(issue.Id);
            }
        }

        if (deferred.Count > 0)
        {
            int reviewIndex = 0;
            foreach (Issue issue in deferred)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await WaitWhilePausedAsync(cancellationToken).ConfigureAwait(false);
                reviewIndex++;
                await ProcessBookAsync(issue, deferred.Count, reviewIndex, ScrapePhase.Reviewing).ConfigureAwait(false);
            }
        }

        return new ScrapeBatchResult(outcomes);

        async Task<bool> ProcessBookAsync(Issue issue, int total, int bookIndex, ScrapePhase phase)
        {
            CurrentIssueId = issue.Id;

            (string? effectiveNumber, int? effectiveYear) = await ResolveEffectiveNumberAndYearAsync(issue, createDbContext, cancellationToken).ConfigureAwait(false);
            CurrentBookNumber = effectiveNumber;
            string bookLabel = BookLabel(issue, effectiveNumber);
            CurrentBookLabel = bookLabel;

            ComicFormatKind bookFormat = ComicFormatHints.Detect(issue.EffectiveFormat(), issue.FilePath);
            CurrentBookFormat = bookFormat;
            int? scoringYear = effectiveYear ?? ComicFormatHints.YearHint(issue.Series?.Name, issue.FilePath);

            string? designation = ComicFormatHints.IssueDesignation(issue.FilePath);
            string fileTitleKey = Metadata.TitleNormalizer.StripDown((ComicFormatHints.FileTitle(issue.FilePath) ?? string.Empty).ToLowerInvariant());

            onProgress?.Invoke(phase, total, bookIndex, issue, bookLabel);

            void Record(ScrapeOutcomeKind kind, string? reason = null)
            {
                var outcome = new ScrapeBookOutcome(issue.Id, bookLabel, kind, reason);
                outcomes.Add(outcome);
                OutcomeRecorded?.Invoke(outcome);
            }

            if (issue.ScrapePermanentlySkipped)
            {
                Record(ScrapeOutcomeKind.NoMatchFound, "Permanently skipped");
                return false;
            }

            string? seriesName = issue.Series?.Name is { } libraryName ? ComicFormatHints.SearchName(libraryName, issue.FilePath) : null;

            if (phase != ScrapePhase.Reviewing && _settings.AutoChooseTopMatch
                && await TryResolveByIdAsync(issue, createDbContext, cancellationToken).ConfigureAwait(false) is { } exact)
            {
                if (!string.IsNullOrWhiteSpace(seriesName))
                {
                    _matchMemory.RecordChoice(ComicVineMatchMemory.NormalizeSearchKey(seriesName), exact.Volume.Id);
                }

                seriesChoice[(Provider, issue.SeriesId, bookFormat, fileTitleKey)] = exact.Volume;

                await ApplyVolumeAndIssueAsync(issue, exact.Volume, exact.Details, createDbContext, cancellationToken).ConfigureAwait(false);
                Record(ScrapeOutcomeKind.Applied, $"Matched \"{exact.Volume.Name}\" by {exact.How}");
                return false;
            }

            if (string.IsNullOrWhiteSpace(seriesName))
            {
                Record(ScrapeOutcomeKind.NoMatchFound, "No series name on file");
                return false;
            }

            string searchKey = ComicVineMatchMemory.NormalizeSearchKey(seriesName);

            bool searchFailed = false;
            string? searchFailureReason = null;
            bool hasAmbiguousIdentifierMatches = false;
            var identifierSeriesCache = new Dictionary<ComicProvider, IReadOnlyList<ComicVineVolumeSearchResult>>();

            async Task<RankedSearch> SearchAndRank(string query, CancellationToken ct, BookFacts? overrides = null)
            {
                searchFailed = false;
                searchFailureReason = null;
                string? scoredNumber = overrides?.Number is { Length: > 0 } fixedNumber ? fixedNumber : effectiveNumber;
                string scoredLabel = BookLabel(issue, scoredNumber);
                int? queryYear = overrides?.Year
                    ?? (string.Equals(query, seriesName, StringComparison.Ordinal)
                        ? scoringYear
                        : ComicFormatHints.YearHint(query, null) ?? scoringYear);
                IReadOnlyList<ComicVineVolumeSearchResult> found;
                try
                {
                    bool comicVineQuery = Provider == ComicProvider.ComicVine;
                    string fileSafe = ComicFormatHints.CleanQuery(query);
                    string cleaned = comicVineQuery
                        ? SearchTermCleaner.Clean(StripIgnoredSearchTerms(fileSafe), alternate: false)
                        : StripIgnoredSearchTerms(fileSafe);
                    found = string.IsNullOrWhiteSpace(cleaned)
                        ? Array.Empty<ComicVineVolumeSearchResult>()
                        : await _comicVine.SearchVolumesAsync(cleaned, cancellationToken: ct).ConfigureAwait(false);
                    if (comicVineQuery && found.Count == 0 && cleaned.Length > 0)
                    {
                        string alternate = SearchTermCleaner.Clean(cleaned, alternate: true);
                        if (alternate.Length > 0 && alternate != cleaned)
                        {
                            found = await _comicVine.SearchVolumesAsync(alternate, cancellationToken: ct).ConfigureAwait(false);
                        }
                    }
                }
                catch (ComicVineException ex) when (!IsCredentialFailure(ex))
                {
                    searchFailed = true;
                    searchFailureReason = ex.Message;
                    return RankedSearch.Empty(scoredLabel, queryYear, scoredNumber);
                }

                if (designation is not null)
                {
                    try
                    {
                        var byDesignation = await _comicVine.SearchVolumesAsync(designation, cancellationToken: ct).ConfigureAwait(false);
                        var seen = found.Select(f => f.Id).ToHashSet();
                        found = found.Concat(byDesignation.Where(d => seen.Add(d.Id))).ToList();
                    }
                    catch (ComicVineException ex) when (!IsCredentialFailure(ex))
                    {
                    }
                }

                if (!string.IsNullOrWhiteSpace(scoredNumber) && _comicVine is IScrapeIssueFirstSearch byIssue)
                {
                    try
                    {
                        string issueQuery = StripIgnoredSearchTerms(ComicFormatHints.CleanQuery(query));
                        var throughIssue = await byIssue.FindSeriesByIssueAsync(issueQuery, scoredNumber, queryYear, ct).ConfigureAwait(false);
                        var known = found.Select(f => f.Id).ToHashSet();
                        found = found.Concat(throughIssue.Where(t => known.Add(t.Id))).ToList();
                    }
                    catch (ComicVineException ex) when (!IsCredentialFailure(ex))
                    {
                    }
                }

                if (Provider == ComicProvider.VerseDB && _comicVine is IScrapeIdentifierSeriesSearch byIdentifier)
                {
                    if (!identifierSeriesCache.TryGetValue(Provider, out var identifierSeries))
                    {
                        try
                        {
                            string? linkedIssueId;
                            using (PaperbunkrDbContext idContext = createDbContext())
                            {
                                linkedIssueId = idContext.ComicMetadataExternalIds
                                    .Where(link => link.EntityKind == ComicMetadataEntityKind.Issue && link.EntityId == issue.Id && link.Provider == ComicProvider.VerseDB)
                                    .Select(link => link.ExternalId)
                                    .FirstOrDefault();
                            }

                            var identifierSearch = await byIdentifier.FindSeriesByIdentifiersAsync(linkedIssueId, issue.Upc, issue.ISBN, ct).ConfigureAwait(false);
                            identifierSeries = identifierSearch.Series;
                            hasAmbiguousIdentifierMatches |= identifierSearch.IsAmbiguous;
                        }
                        catch (ComicVineException ex) when (!IsCredentialFailure(ex))
                        {
                            identifierSeries = Array.Empty<ComicVineVolumeSearchResult>();
                        }

                        identifierSeriesCache[Provider] = identifierSeries;
                    }

                    var known = found.Select(result => result.Id).ToHashSet();
                    found = found.Concat(identifierSeries.Where(result => known.Add(result.Id))).ToList();
                }

                found = ApplyAdvancedFilters(found);
                var scored = found
                    .Select(c => new ScoredVolume(c, MatchScoreCalculator.Explain(
                        designation is null ? ComicFormatHints.CleanQuery(seriesName) : $"{ComicFormatHints.CleanQuery(seriesName)} {designation}",
                        issue.EffectiveFormat(),
                        scoredNumber,
                        queryYear,
                        c,
                        _matchMemory.WasChosen(searchKey, c.Id),
                        DateTime.UtcNow.Year).With(ComicFormatHints.AgreementReason(bookFormat, c.Name))))
                    .OrderByDescending(c => c.Score)
                    .ToList();

                if (_settings.MaxSearchResults is not int max || max <= 0 || scored.Count <= max)
                {
                    return new RankedSearch(scored, scoredLabel, queryYear, scoredNumber,
                        hasAmbiguousIdentifierMatches ? "VerseDB returned multiple barcode matches. Choose a series and issue below; no match will be applied automatically." : null);
                }

                string wantedTitle = ComicFormatHints.CleanQuery(query);
                return new RankedSearch(scored.Take(max)
                    .Concat(scored.Skip(max).Where(c => Metadata.TitleNormalizer.NamesMatch(c.Volume.Name, wantedTitle)))
                    .ToList(), scoredLabel, queryYear, scoredNumber,
                    hasAmbiguousIdentifierMatches ? "VerseDB returned multiple barcode matches. Choose a series and issue below; no match will be applied automatically." : null);
            }

            if (seriesChoice.TryGetValue((Provider, issue.SeriesId, bookFormat, fileTitleKey), out var sameSeries))
            {
                if (KnownIssueFor(sameSeries.Id, effectiveNumber) is not null)
                {
                    await ApplyAsync(issue, sameSeries, effectiveNumber, createDbContext, cancellationToken).ConfigureAwait(false);
                    Record(ScrapeOutcomeKind.Applied, $"Matched \"{sameSeries.Name}\" (same series as an earlier comic)");
                    return false;
                }
            }

            while (true)
            {
                MatchChoice? choice = null;
                ComicVineVolumeSearchResult? chosen;
                if (phase == ScrapePhase.Reviewing)
                {
                    var ranked = await SearchAndRank(seriesName, cancellationToken).ConfigureAwait(false);
                    try
                    {
                        choice = await matchReview!(bookLabel, seriesName, ranked, SearchAndRank, cancellationToken).ConfigureAwait(false);
                        chosen = choice?.Volume;
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        Record(ScrapeOutcomeKind.SkippedByUser, "Review dialog closed");
                        return false;
                    }
                }
                else if (_settings.AutoChooseTopMatch)
                {
                    bool allowDefer = phase == ScrapePhase.AutoMatching;

                    var ranked = await SearchAndRank(seriesName, cancellationToken).ConfigureAwait(false);
                    if (ranked.Count == 0)
                    {
                        if (searchFailed)
                        {
                            if (allowDefer)
                            {
                                return true;
                            }

                            Record(ScrapeOutcomeKind.Failed, searchFailureReason);
                            return false;
                        }

                        if (allowDefer)
                        {
                            return true;
                        }

                        if (isInteractive && matchReview is not null)
                        {
                            try
                            {
                                choice = await matchReview(bookLabel, seriesName, ranked, SearchAndRank, cancellationToken).ConfigureAwait(false);
                                chosen = choice?.Volume;
                            }
                            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                            {
                                Record(ScrapeOutcomeKind.SkippedByUser, "Review dialog closed");
                                return false;
                            }
                        }
                        else
                        {
                            Record(ScrapeOutcomeKind.NoMatchFound, "No search results");
                            return false;
                        }
                    }
                    else
                    {
                        bool passedCoverGate = _getCoverPath is null
                            || await PassesCoverHashGateAsync(issue.Id, effectiveNumber, ranked, cancellationToken).ConfigureAwait(false);

                        ComicVineVolumeSearchResult? confirmed = hasAmbiguousIdentifierMatches
                            ? null
                            : passedCoverGate
                                ? ranked[0].Volume
                                : await TryCoverTieBreakAsync(issue.Id, effectiveNumber, ranked, cancellationToken).ConfigureAwait(false);

                        if (confirmed is not null)
                        {
                            chosen = confirmed;
                        }
                        else if (allowDefer)
                        {
                            return true;
                        }
                        else if (isInteractive && matchReview is not null)
                        {
                            try
                            {
                                choice = await matchReview(bookLabel, seriesName, ranked, SearchAndRank, cancellationToken).ConfigureAwait(false);
                                chosen = choice?.Volume;
                            }
                            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                            {
                                Record(ScrapeOutcomeKind.SkippedByUser, "Review dialog closed");
                                return false;
                            }
                        }
                        else
                        {
                            Record(ScrapeOutcomeKind.NoMatchFound, "Couldn't confirm the cover match");
                            return false;
                        }
                    }
                }
                else if (isInteractive && matchReview is not null)
                {
                    var ranked = await SearchAndRank(seriesName, cancellationToken).ConfigureAwait(false);
                    try
                    {
                        choice = await matchReview(bookLabel, seriesName, ranked, SearchAndRank, cancellationToken).ConfigureAwait(false);
                                chosen = choice?.Volume;
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        Record(ScrapeOutcomeKind.SkippedByUser, "Review dialog closed");
                        return false;
                    }
                }
                else
                {
                    Record(ScrapeOutcomeKind.NoMatchFound, "Not searched (unattended, confirmation required)");
                    return false;
                }

                if (chosen is null)
                {
                    bool wasPermanent;
                    using (var checkContext = createDbContext())
                    {
                        wasPermanent = checkContext.Issues.Where(i => i.Id == issue.Id).Select(i => i.ScrapePermanentlySkipped).FirstOrDefault();
                    }

                    Record(ScrapeOutcomeKind.SkippedByUser, wasPermanent ? "Skipped permanently" : "Skipped");
                    return false;
                }

                _matchMemory.RecordChoice(searchKey, chosen.Id);
                seriesChoice[(Provider, issue.SeriesId, bookFormat, fileTitleKey)] = chosen;

                if (choice?.CorrectedFacts is { } corrected)
                {
                    await SaveCorrectedFactsAsync(issue.Id, corrected, createDbContext, cancellationToken).ConfigureAwait(false);
                    effectiveNumber = corrected.Number is { Length: > 0 } correctedNumber ? correctedNumber : effectiveNumber;
                    CurrentBookNumber = effectiveNumber;
                }

                if (choice?.Issue is { } pickedIssue)
                {
                    ComicVineIssueDetails? pickedDetails = await SafeGetIssueDetailsAsync(pickedIssue.Id, cancellationToken).ConfigureAwait(false);
                    await ApplyVolumeAndIssueAsync(issue, chosen, pickedDetails, createDbContext, cancellationToken).ConfigureAwait(false);
                    Record(ScrapeOutcomeKind.Applied, $"Matched \"{chosen.Name}\" #{pickedIssue.IssueNumber}");
                    return false;
                }

                bool showIssueDialog = isInteractive && interactiveIssueReview is not null
                    && (hasAmbiguousIdentifierMatches || !_settings.AutoChooseTopMatch && _settings.ConfirmIssueMatch);
                if (!showIssueDialog)
                {
                    await ApplyAsync(issue, chosen, effectiveNumber, createDbContext, cancellationToken).ConfigureAwait(false);
                    Record(ScrapeOutcomeKind.Applied, $"Matched \"{chosen.Name}\"");
                    return false;
                }

                (IReadOnlyList<ComicVineIssueSummary> allIssues, ComicVineIssueSummary? autoMatched) =
                    await LoadIssueSummariesAsync(chosen.Id, effectiveNumber, cancellationToken).ConfigureAwait(false);
                if (allIssues.Count == 0)
                {
                    await ApplyVolumeAndIssueAsync(issue, chosen, details: null, createDbContext, cancellationToken).ConfigureAwait(false);
                    Record(ScrapeOutcomeKind.Applied, $"Matched \"{chosen.Name}\"");
                    return false;
                }

                ComicVineIssueReviewResult issueResult;
                try
                {
                    issueResult = await interactiveIssueReview!(bookLabel, chosen, allIssues, autoMatched, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    Record(ScrapeOutcomeKind.SkippedByUser, "Issue dialog closed");
                    return false;
                }

                switch (issueResult.Outcome)
                {
                    case ComicVineIssueReviewOutcome.WentBack:
                        continue;

                    case ComicVineIssueReviewOutcome.Skipped:
                        await ApplyVolumeAndIssueAsync(issue, chosen, details: null, createDbContext, cancellationToken).ConfigureAwait(false);
                        Record(ScrapeOutcomeKind.Applied, $"Matched \"{chosen.Name}\" (issue not confirmed)");
                        return false;

                    case ComicVineIssueReviewOutcome.Confirmed:
                        ComicVineIssueDetails? details = await SafeGetIssueDetailsAsync(issueResult.Issue!.Id, cancellationToken).ConfigureAwait(false);
                        await ApplyVolumeAndIssueAsync(issue, chosen, details, createDbContext, cancellationToken).ConfigureAwait(false);
                        Record(ScrapeOutcomeKind.Applied, $"Matched \"{chosen.Name}\" #{issueResult.Issue!.IssueNumber}");
                        return false;

                    default:
                        throw new InvalidOperationException($"Unexpected {nameof(ComicVineIssueReviewOutcome)}: {issueResult.Outcome}");
                }
            }
        }
    }

    private async Task<bool> PassesCoverHashGateAsync(int issueId, string? bookNumber, IReadOnlyList<ScoredVolume> ranked, CancellationToken cancellationToken)
    {
        double? runnerUp = null;
        if (IsFirstIssueOrUnnumbered(bookNumber) && ranked.Count >= 2)
        {
            ulong? primary, secondary;
            if (_settings.Speed == ScrapeSpeed.Careful)
            {
                primary = await HashRemoteCoverAsync(ranked[0].Volume.ImageUrl, cancellationToken).ConfigureAwait(false);
                secondary = await HashRemoteCoverAsync(ranked[1].Volume.ImageUrl, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var both = await Task.WhenAll(
                    HashRemoteCoverAsync(ranked[0].Volume.ImageUrl, cancellationToken),
                    HashRemoteCoverAsync(ranked[1].Volume.ImageUrl, cancellationToken)).ConfigureAwait(false);
                (primary, secondary) = (both[0], both[1]);
            }

            if (primary is not null && secondary is not null)
            {
                runnerUp = CoverPerceptualHash.Similarity(primary.Value, secondary.Value);
            }

            if (ranked.Count >= 3 && primary is not null)
            {
                ulong? tertiary = await HashRemoteCoverAsync(ranked[2].Volume.ImageUrl, cancellationToken).ConfigureAwait(false);
                if (tertiary is not null)
                {
                    runnerUp = Math.Max(runnerUp ?? 0, CoverPerceptualHash.Similarity(primary.Value, tertiary.Value));
                }
            }
        }

        ulong? localHash = CoverPerceptualHash.HashFromFile(_getCoverPath!(issueId));
        if (localHash is null)
        {
            return Decide(new CoverCheck(null, runnerUp, null));
        }

        ComicVineVolumeSearchResult top = ranked[0].Volume;
        ComicVineIssueSummary? matchedIssue = null;
        if (!string.IsNullOrWhiteSpace(bookNumber))
        {
            try
            {
                matchedIssue = await FindIssueSummaryAsync(top.Id, bookNumber, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException ex) when (!IsCredentialFailure(ex))
            {
            }
        }

        if (MetronCoverHash.Parse(matchedIssue?.CoverHash) is ulong published)
        {
            bool same = MetronCoverHash.FromFile(_getCoverPath!(issueId)) is ulong local && MetronCoverHash.IsMatch(local, published);
            return Decide(new CoverCheck(null, runnerUp, same));
        }

        ulong? remoteHash = await HashRemoteCoverAsync(matchedIssue is null ? top.ImageUrl : matchedIssue.ImageUrl, cancellationToken).ConfigureAwait(false);
        return Decide(new CoverCheck(remoteHash is null ? null : CoverPerceptualHash.Similarity(localHash.Value, remoteHash.Value), runnerUp, null));

        bool Decide(CoverCheck check)
        {
            ScrapeDecisionHistory.Shared?.Record(check);
            return ConfidencePolicy.Passes(_settings.Strictness, check);
        }
    }

    private async Task<ComicVineVolumeSearchResult?> TryCoverTieBreakAsync(int issueId, string? bookNumber, IReadOnlyList<ScoredVolume> ranked, CancellationToken cancellationToken)
    {
        if (Provider != ComicProvider.Metron || _getCoverPath is null || string.IsNullOrWhiteSpace(bookNumber) || ranked.Count < 2
            || MetronCoverHash.FromFile(_getCoverPath(issueId)) is not ulong local)
        {
            return null;
        }

        ComicVineVolumeSearchResult? match = null;
        foreach (var (volume, _) in ranked.Skip(1).Take(2))
        {
            ComicVineIssueSummary? candidate;
            try
            {
                candidate = await FindIssueSummaryAsync(volume.Id, bookNumber, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException ex) when (!IsCredentialFailure(ex))
            {
                continue;
            }

            if (MetronCoverHash.Parse(candidate?.CoverHash) is ulong published && MetronCoverHash.IsMatch(local, published))
            {
                if (match is not null)
                {
                    return null;
                }

                match = volume;
            }
        }

        return match;
    }

    private async Task<(ComicVineVolumeSearchResult Volume, ComicVineIssueDetails Details, string How)?> TryResolveByIdAsync(Issue issue, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken)
    {
        if (Provider is not (ComicProvider.Metron or ComicProvider.VerseDB))
        {
            return null;
        }

        int? metronId = null;
        int? comicVineId = null;
        int? verseDbId = null;
        string? upc;
        string? isbn;
        using (PaperbunkrDbContext context = createDbContext())
        {
            var links = context.ComicMetadataExternalIds
                .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue && e.EntityId == issue.Id)
                .Select(e => new { e.Provider, e.ExternalId })
                .ToList();
            foreach (var link in links)
            {
                if (int.TryParse(link.ExternalId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id) && id > 0)
                {
                    if (link.Provider == ComicProvider.Metron)
                    {
                        metronId = id;
                    }
                    else if (link.Provider == ComicProvider.ComicVine)
                    {
                        comicVineId = id;
                    }
                    else if (link.Provider == ComicProvider.VerseDB)
                    {
                        verseDbId = id;
                    }
                }
            }

            var identifiers = context.Issues.Where(i => i.Id == issue.Id).Select(i => new { i.Upc, i.ISBN }).FirstOrDefault();
            upc = identifiers?.Upc?.Trim();
            isbn = identifiers?.ISBN?.Trim();
        }

        try
        {
            int? issueId = Provider switch
            {
                ComicProvider.Metron => metronId,
                ComicProvider.VerseDB => verseDbId,
                _ => null,
            };
            string how = Provider == ComicProvider.Metron ? "its Metron id" : "its VerseDB id";

            if (issueId is null && Provider == ComicProvider.Metron && _comicVine is IComicIssueLookup lookup)
            {
                if (comicVineId is int cv)
                {
                    var hits = await lookup.FindIssuesByComicVineIdAsync(cv, cancellationToken).ConfigureAwait(false);
                    if (hits.Count == 1)
                    {
                        (issueId, how) = (hits[0].IssueId, "its ComicVine id");
                    }
                }

                if (issueId is null && upc is { Length: >= 12 } && upc.All(char.IsAsciiDigit))
                {
                    var hits = await lookup.FindIssuesByUpcAsync(upc, cancellationToken).ConfigureAwait(false);
                    if (hits.Count == 1)
                    {
                        (issueId, how) = (hits[0].IssueId, "its barcode");
                    }
                }
            }

            if (issueId is null && Provider == ComicProvider.VerseDB && _comicVine is IComicIssueLookup verseDbLookup)
            {
                if (!string.IsNullOrWhiteSpace(upc))
                {
                    var hits = await verseDbLookup.FindIssuesByUpcAsync(upc, cancellationToken).ConfigureAwait(false);
                    if (hits.Count == 1)
                    {
                        (issueId, how) = (hits[0].IssueId, "its barcode");
                    }
                }

                if (issueId is null && !string.IsNullOrWhiteSpace(isbn) && _comicVine is IScrapeIsbnIssueLookup isbnLookup)
                {
                    var hits = await isbnLookup.FindIssuesByIsbnAsync(isbn, cancellationToken).ConfigureAwait(false);
                    if (hits.Count == 1)
                    {
                        (issueId, how) = (hits[0].IssueId, "its ISBN");
                    }
                }
            }

            if (issueId is null)
            {
                return null;
            }

            ComicVineIssueDetails? details = await _comicVine.GetIssueDetailsAsync(issueId.Value, cancellationToken).ConfigureAwait(false);
            if (details is null || details.VolumeId <= 0)
            {
                return null;
            }

            ComicVineVolumeDetails? volume = await _comicVine.GetVolumeDetailsAsync(details.VolumeId, cancellationToken).ConfigureAwait(false);
            return volume is null
                ? null
                : (new ComicVineVolumeSearchResult(volume.Id, volume.Name, volume.StartYear, volume.Publisher, volume.CountOfIssues, volume.ImageUrl, volume.Status, volume.Description), details, how);
        }
        catch (ComicVineException ex) when (!IsCredentialFailure(ex))
        {
            return null;
        }
    }

    public static bool IsCredentialFailure(ComicVineException ex) => (ex.ApiStatusCode == 100 && ex.HttpStatus == 401) || ex.HttpStatus == 403;

    private static bool IsFirstIssueOrUnnumbered(string? bookNumber) =>
        string.IsNullOrWhiteSpace(bookNumber)
        || (double.TryParse(bookNumber.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) && n == 1.0);

    private static async Task<ulong?> HashRemoteCoverAsync(string? imageUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        var cache = Caching.ProviderCache.Shared;
        if (cache is not null && cache.TryGet<ulong>("Covers", Caching.ProviderCacheKind.CoverHash, imageUrl, out var known))
        {
            return known;
        }

        try
        {
            byte[] bytes = ComicVineImagePacer.IsComicVineImage(imageUrl)
                ? await ComicVineImagePacer.RunAsync(() => CoverHttp.GetByteArrayAsync(imageUrl, cancellationToken), cancellationToken).ConfigureAwait(false)
                : await CoverHttp.GetByteArrayAsync(imageUrl, cancellationToken).ConfigureAwait(false);
            ulong? hash = CoverPerceptualHash.HashFromBytes(bytes);
            if (hash is { } value)
            {
                cache?.Set("Covers", Caching.ProviderCacheKind.CoverHash, imageUrl, value);
            }

            return hash;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private IReadOnlyList<ComicVineVolumeSearchResult> ApplyAdvancedFilters(IReadOnlyList<ComicVineVolumeSearchResult> candidates)
    {
        return candidates.Where(PassesYearAndPublisherFilters).ToList();
    }

    private bool PassesYearAndPublisherFilters(ComicVineVolumeSearchResult candidate)
    {
        if (_settings.NeverIgnoreThreshold is int threshold && candidate.CountOfIssues is int count && count >= threshold)
        {
            return true;
        }

        bool yearPasses = !int.TryParse(candidate.StartYear, out int year)
            || ((_settings.IgnoreVolumesBeforeYear is not int minYear || year >= minYear)
                && (_settings.IgnoreVolumesAfterYear is not int maxYear || year <= maxYear));

        bool publisherPasses = _settings.IgnoredPublishers.Count == 0
            || candidate.Publisher is null
            || !_settings.IgnoredPublishers.Any(p => string.Equals(p.Trim(), candidate.Publisher.Trim(), StringComparison.OrdinalIgnoreCase));

        return yearPasses && publisherPasses;
    }

    private string StripIgnoredSearchTerms(string query)
    {
        List<string> terms = _settings.IgnoredSearchTerms
            .Where(t => t.Length > 0 && t.All(char.IsLetterOrDigit))
            .Select(System.Text.RegularExpressions.Regex.Escape)
            .ToList();

        if (terms.Count == 0)
        {
            return query;
        }

        string pattern = $@"\b(?:{string.Join('|', terms)})\b";
        return System.Text.RegularExpressions.Regex.Replace(query, pattern, string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    private async Task ApplyAsync(Issue issue, ComicVineVolumeSearchResult volume, string? bookNumber, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken)
    {
        ComicVineIssueDetails? details = await FindIssueDetailsAsync(volume.Id, bookNumber, cancellationToken).ConfigureAwait(false);
        await ApplyVolumeAndIssueAsync(issue, volume, details, createDbContext, cancellationToken).ConfigureAwait(false);
    }

    private async Task ApplyVolumeAndIssueAsync(Issue issue, ComicVineVolumeSearchResult volume, ComicVineIssueDetails? details, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken)
    {
        using PaperbunkrDbContext context = createDbContext();
        Issue? tracked = await context.Issues.Include(i => i.Series).ThenInclude(s => s!.Titles)
            .FirstOrDefaultAsync(i => i.Id == issue.Id, cancellationToken).ConfigureAwait(false);
        if (tracked is null)
        {
            return;
        }

        SeriesPlacement placement = tracked.Series is null
            ? new SeriesPlacement(null!, false, false, null)
            : SeriesSplit.Resolve(context, tracked, Provider, volume);
        bool ownsSeries = tracked.Series is not null && placement.OwnsSeries;

        string? resolved = !_settings.ConvertImprints || volume.Publisher is null
            ? volume.Publisher
            : ComicVineImprints.FindParentPublisher(volume.Publisher, _settings.ImprintOverrides);
        bool wasRecognizedImprint = _settings.ConvertImprints && volume.Publisher is not null && resolved != volume.Publisher;

        string? Alias(string? value) => value is not null && _settings.PublisherAliases.TryGetValue(value, out var alias) ? alias : value;

        if (wasRecognizedImprint)
        {
            string? aliasedPublisher = Alias(resolved);
            string? aliasedImprint = Alias(volume.Publisher);

            if (ShouldWrite(ScrapeField.Publisher, tracked.Publisher, aliasedPublisher))
            {
                tracked.Publisher = aliasedPublisher;
            }

            if (ShouldWrite(ScrapeField.Imprint, tracked.Imprint, aliasedImprint))
            {
                tracked.Imprint = aliasedImprint;
            }
        }
        else
        {
            string? aliasedPublisher = Alias(resolved);
            if (ShouldWrite(ScrapeField.Publisher, tracked.Publisher, aliasedPublisher))
            {
                tracked.Publisher = aliasedPublisher;
            }
        }

        if (int.TryParse(volume.StartYear, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int startYear) && startYear > 0)
        {
            string year = startYear.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (ShouldWrite(ScrapeField.Volume, tracked.Volume, year))
            {
                tracked.Volume = year;
            }
        }

        if (ownsSeries && ShouldWrite(ScrapeField.Series, tracked.Series!.Name, volume.Name)
            && !string.Equals(tracked.Series.Name, volume.Name, StringComparison.Ordinal))
        {
            if (!placement.Moved && tracked.Series.Id != 0)
            {
                SeriesSplit.RememberNameBeforeRename(tracked.Series);
            }

            tracked.Series.Name = volume.Name;
        }

        if (volume.CountOfIssues is int volumeCount && volumeCount > 0
            && ShouldWrite(ScrapeField.Count, tracked.Count.HasValue, true))
        {
            tracked.Count = volumeCount;
        }

        ApplySeriesFacts(ownsSeries ? tracked.Series : null, volume.Status, volume.Description);
        if (ownsSeries && Provider == ComicProvider.Metron
            && (tracked.Series!.Status == SeriesStatus.Unknown || string.IsNullOrWhiteSpace(tracked.Series.Summary)))
        {
            ComicVineVolumeDetails? seriesFacts = null;
            try
            {
                seriesFacts = await _comicVine.GetVolumeDetailsAsync(volume.Id, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException ex) when (!IsCredentialFailure(ex))
            {
            }

            if (seriesFacts is not null)
            {
                ApplySeriesFacts(tracked.Series, seriesFacts.Status, seriesFacts.Description);
            }
        }

        if (details is not null)
        {
            StoryArcPositions? arcPositions = null;
            if (_settings.EnabledScrapeFields.Contains(ScrapeField.StoryArcOrder) && details.StoryArcs.Count > 0)
            {
                arcPositions = await ArcOrder.ComputeAsync(details.StoryArcs, details.Id, cancellationToken).ConfigureAwait(false);
            }

            ApplyIssueDetails(tracked, details, arcPositions);
            await ApplySecondarySourceAsync(tracked, details, cancellationToken).ConfigureAwait(false);
        }

        if (ownsSeries)
        {
            ApplySeriesFields(tracked.Series!, tracked, details);
        }

        tracked.MetadataSource = Provider;

        if (DryRun)
        {
            var changes = ScrapeProposal.Collect(context).ToList();
            if (placement.Moved)
            {
                bool isNew = placement.Target.Id == 0;
                changes.Insert(0, new ScrapeFieldChange(ScrapeProposal.MovedToSeriesField, placement.PreviousSeriesName ?? "—", placement.Target.Name + (isNew ? " (new series)" : string.Empty), true));
            }

            _proposals.Add(new ScrapeProposal(issue.Id, CurrentBookLabel ?? $"#{issue.Number}", Provider, volume, details, changes));
            return;
        }

        if (_excludedFields is { Count: > 0 } excludedHere)
        {
            ScrapeProposal.Revert(context, excludedHere);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        CharacterResolver.SyncFromIssue(context, tracked.Id);
        TeamResolver.SyncFromIssue(context, tracked.Id);
        LocationResolver.SyncFromIssue(context, tracked.Id);
        CreatorResolver.SyncFromIssue(context, tracked.Id);
        PublisherResolver.SyncIssue(context, tracked.Id);

        if (ownsSeries)
        {
            ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Series, Provider, tracked.SeriesId, volume.Id);
        }
        if (details is not null)
        {
            ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Issue, Provider, tracked.Id, details.Id);
            ComicMetadataExternalIdSync.SyncFromIssueDetails(context, tracked.Id, Provider, details);
            ContinuityMetronMatchResolver.SyncFromIssueDetails(context, tracked.SeriesId, Provider, details.Universes);
            if (Provider == ComicProvider.Metron && _comicVine is IMetronUniverses universeSource)
            {
                foreach (int universeId in details.Universes.Where(universe => universe.ExternalId is > 0)
                             .Select(universe => universe.ExternalId!.Value).Distinct())
                {
                    if (!_metronUniversesRefreshed.Add(universeId)) continue;
                    try
                    {
                        await ContinuityMetronMatchResolver.RefreshUniverseDetailsAsync(context, universeSource, universeId, cancellationToken).ConfigureAwait(false);
                    }
                    catch (ComicVineException ex) when (!IsCredentialFailure(ex))
                    {
                        _metronUniversesRefreshed.Remove(universeId);
                    }
                }
            }
            IssueVariantCoverSync.SyncFromIssueDetails(context, tracked.Id, details.Variants);

            if (Provider == ComicProvider.VerseDB && ProviderBridge is { } bridge)
            {
                try
                {
                    var bridged = await ProviderIssueBridge.LinkVerseDbIssueToMetronAsync(context, tracked.Id, bridge, cancellationToken).ConfigureAwait(false);
                    if (bridged.Outcome == ProviderBridgeOutcome.Linked)
                    {
                        Interlocked.Increment(ref _bridgeLinked);
                    }
                }
                catch (HttpRequestException)
                {
                }
            }

            if (details.GcdId is int gcdIssueId)
            {
                tracked.GcdIssueId = gcdIssueId;
            }
        }
    }

    public Func<ComicProvider, ComicVineIssueDetails, CancellationToken, Task<ComicVineIssueDetails?>>? SecondaryDetails { get; init; }

    public IProviderBridgeSource? ProviderBridge { get; init; }

    private int _bridgeLinked;

    public int BridgeLinked => Volatile.Read(ref _bridgeLinked);

    private async Task ApplySecondarySourceAsync(Issue tracked, ComicVineIssueDetails primary, CancellationToken cancellationToken)
    {
        if (Provider == ComicProvider.VerseDB)
        {
            return;
        }

        var other = Provider == ComicProvider.Metron ? ComicProvider.ComicVine : ComicProvider.Metron;
        var preferOther = _settings.FieldSourcePreference
            .Where(p => p.Value == other && _settings.EnabledScrapeFields.Contains(p.Key) && ScrapeSettings.SourcePreferableFields.Contains(p.Key))
            .Select(p => p.Key)
            .ToHashSet();
        bool fillBlanks = _settings.FillBlanksFromComicVine && Provider == ComicProvider.Metron;
        if (SecondaryDetails is null || (preferOther.Count == 0 && !fillBlanks))
        {
            return;
        }

        ComicVineIssueDetails? secondary;
        try
        {
            secondary = await SecondaryDetails(Provider, primary, cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException)
        {
            return;
        }

        if (secondary is null)
        {
            return;
        }

        if (preferOther.Count > 0)
        {
            IssueDetailsApplier.Apply(tracked, secondary, new ScrapeFieldPolicy { Enabled = preferOther, OverwriteExisting = true, IgnoreBlankValues = true }, arcPositions: null);
        }

        if (fillBlanks)
        {
            var blanksOnly = new ScrapeFieldPolicy { Enabled = new HashSet<ScrapeField>(_settings.EnabledScrapeFields), OverwriteExisting = false, IgnoreBlankValues = true };
            IssueDetailsApplier.Apply(tracked, secondary, blanksOnly, arcPositions: null);
        }
    }

    private void ApplySeriesFields(Series series, Issue issue, ComicVineIssueDetails? details)
    {
        var locks = Metadata.Manga.MangaFieldLocks.Parse(series.LockedFields);
        void Write(ScrapeField field, string lockKey, string? current, string? value, Action<string> set)
        {
            if (!string.IsNullOrWhiteSpace(value) && !locks.Contains(lockKey) && ShouldWrite(field, current, value))
            {
                set(value.Trim());
            }
        }

        Write(ScrapeField.Publisher, Metadata.Manga.MangaInheritedFields.Publisher, series.Publisher, issue.Publisher, v => series.Publisher = v);
        Write(ScrapeField.Imprint, Metadata.Manga.MangaInheritedFields.Imprint, series.Imprint, issue.Imprint, v => series.Imprint = v);
        if (details is not null)
        {
            Write(ScrapeField.Genre, Metadata.Manga.MangaInheritedFields.Genre, series.Genre, details.Genres.Count == 0 ? null : string.Join(", ", details.Genres), v => series.Genre = v);
            Write(ScrapeField.AgeRating, Metadata.Manga.MangaInheritedFields.AgeRating, series.AgeRating, details.AgeRating, v => series.AgeRating = v);
            Write(ScrapeField.Series, "SortName", series.SortName, details.SeriesSortName, v => series.SortName = v);
        }
    }

    private void ApplyIssueDetails(Issue tracked, ComicVineIssueDetails details, StoryArcPositions? arcPositions) =>
        IssueDetailsApplier.Apply(tracked, details, _settings.ToPolicy(), arcPositions);

    private StoryArcOrderResolver? _arcOrder;

    private StoryArcOrderResolver ArcOrder => _arcOrder ??= new StoryArcOrderResolver(
        (arcId, ct) => _comicVine.GetStoryArcIssuesAsync(arcId, ct),
        Path.Combine(AppDataPaths.Root, "arc_overrides.json"));

    private async Task<ComicVineIssueDetails?> FindIssueDetailsAsync(int volumeId, string? bookNumber, CancellationToken cancellationToken)
    {
        try
        {
            ComicVineIssueSummary? summary = await FindIssueSummaryAsync(volumeId, bookNumber, cancellationToken).ConfigureAwait(false);
            return summary is null
                ? null
                : await _comicVine.GetIssueDetailsAsync(summary.Id, cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException ex) when (!IsCredentialFailure(ex))
        {
            return null;
        }
    }

    internal void ApplySeriesFacts(Series? series, string? status, string? description)
    {
        if (series is null) return;
        if (!Paperbunkr.Data.Metadata.Manga.MangaFieldLocks.IsLocked(series, "Status")
            && series.Status == SeriesStatus.Unknown
            && SeriesStatusNormalizer.Normalize(status) is var normalized && normalized != SeriesStatus.Unknown)
            series.Status = normalized;
        if (_settings.EnabledScrapeFields.Contains(ScrapeField.Summary)
            && !Paperbunkr.Data.Metadata.Manga.MangaFieldLocks.IsLocked(series, "Summary")
            && string.IsNullOrWhiteSpace(series.Summary) && !string.IsNullOrWhiteSpace(description))
            series.Summary = description;
    }

    private readonly Dictionary<(int VolumeId, string Number), ComicVineIssueSummary?> _issueSummaryCache = new();

    private async Task<ComicVineIssueSummary?> FindIssueSummaryAsync(int volumeId, string? bookNumber, CancellationToken cancellationToken)
    {
        var key = (volumeId, bookNumber?.Trim() ?? string.Empty);
        if (_issueSummaryCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        const int maxPages = 20;
        var allSummaries = new List<ComicVineIssueSummary>();
        ComicVineIssueSummary? result = null;

        for (int page = 1; page <= maxPages; page++)
        {
            IReadOnlyList<ComicVineIssueSummary> batch = await _comicVine.SearchIssuesAsync(volumeId, page, cancellationToken).ConfigureAwait(false);
            if (batch.Count == 0)
            {
                break;
            }

            allSummaries.AddRange(batch);

            result = FindByNumber(batch, bookNumber);
            if (result is not null)
            {
                break;
            }
        }

        if (result is null && allSummaries.Count == 1)
        {
            result = allSummaries[0];
        }

        _issueSummaryCache[key] = result;
        RememberVolumeIssues(volumeId, allSummaries);
        return result;
    }

    private readonly Dictionary<int, Dictionary<int, ComicVineIssueSummary>> _volumeIssueMemo = new();

    private void RememberVolumeIssues(int volumeId, IEnumerable<ComicVineIssueSummary> summaries)
    {
        if (!_volumeIssueMemo.TryGetValue(volumeId, out var known))
        {
            _volumeIssueMemo[volumeId] = known = new Dictionary<int, ComicVineIssueSummary>();
        }

        foreach (var summary in summaries)
        {
            known[summary.Id] = summary;
        }
    }

    private ComicVineIssueSummary? KnownIssueFor(int volumeId, string? bookNumber) =>
        _volumeIssueMemo.TryGetValue(volumeId, out var known) ? FindByNumber(known.Values.ToList(), bookNumber) : null;

    public static ComicVineIssueSummary? FindByNumber(IReadOnlyList<ComicVineIssueSummary> summaries, string? bookNumber)
    {
        if (string.IsNullOrWhiteSpace(bookNumber))
        {
            return null;
        }

        string normalized = bookNumber.Trim();
        ComicVineIssueSummary? exact = summaries.FirstOrDefault(s => string.Equals(s.IssueNumber?.Trim(), normalized, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        if (double.TryParse(normalized, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double bookValue))
        {
            return summaries.FirstOrDefault(s =>
                double.TryParse(s.IssueNumber?.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double candidateValue)
                && candidateValue == bookValue);
        }

        return null;
    }

    public async Task<IReadOnlyList<ComicVineIssueSummary>> LoadIssuesAsync(int volumeId, CancellationToken cancellationToken = default) =>
        (await LoadIssueSummariesAsync(volumeId, bookNumber: null, cancellationToken).ConfigureAwait(false)).Summaries;

    public async Task<string?> FindIssueCoverUrlAsync(int volumeId, CancellationToken cancellationToken = default)
    {
        return (await FindIssueSummaryAsync(volumeId, cancellationToken).ConfigureAwait(false))?.ImageUrl;
    }

    public async Task<ComicVineIssueSummary?> FindIssueSummaryAsync(int volumeId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ComicVineIssueSummary> summaries = await LoadIssuesAsync(volumeId, cancellationToken).ConfigureAwait(false);
        return FindByNumber(summaries, CurrentBookNumber)
            ?? (summaries.Count == 1 ? summaries[0] : null);
    }

    private async Task<(IReadOnlyList<ComicVineIssueSummary> Summaries, ComicVineIssueSummary? AutoMatched)> LoadIssueSummariesAsync(
        int volumeId, string? bookNumber, CancellationToken cancellationToken)
    {
        const int maxPages = 20;
        var allSummaries = new List<ComicVineIssueSummary>();
        var seenIds = new HashSet<int>();

        for (int page = 1; page <= maxPages; page++)
        {
            IReadOnlyList<ComicVineIssueSummary> batch;
            try
            {
                batch = await _comicVine.SearchIssuesAsync(volumeId, page, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException ex) when (!IsCredentialFailure(ex))
            {
                break;
            }

            if (batch.Count == 0)
            {
                break;
            }

            RememberVolumeIssues(volumeId, batch);
            bool sawNewIssue = false;
            foreach (ComicVineIssueSummary summary in batch)
            {
                if (seenIds.Add(summary.Id))
                {
                    allSummaries.Add(summary);
                    sawNewIssue = true;
                }
            }

            if (!sawNewIssue)
            {
                break;
            }
        }

        ComicVineIssueSummary? autoMatched = FindByNumber(allSummaries, bookNumber)
            ?? (allSummaries.Count == 1 ? allSummaries[0] : null);
        return (allSummaries, autoMatched);
    }

    private async Task<ComicVineIssueDetails?> SafeGetIssueDetailsAsync(int issueId, CancellationToken cancellationToken)
    {
        try
        {
            return await _comicVine.GetIssueDetailsAsync(issueId, cancellationToken).ConfigureAwait(false);
        }
        catch (ComicVineException ex) when (!IsCredentialFailure(ex))
        {
            return null;
        }
    }

    public async Task<double?> CoverSimilarityAsync(int issueId, ComicVineIssueSummary? issue, string? fallbackImageUrl, CancellationToken cancellationToken = default)
    {
        string? localPath = _getCoverPath?.Invoke(issueId);
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return null;
        }

        if (MetronCoverHash.Parse(issue?.CoverHash) is ulong published && MetronCoverHash.FromFile(localPath) is ulong localPublished)
        {
            return 1.0 - MetronCoverHash.Distance(localPublished, published) / 64.0;
        }

        if (CoverPerceptualHash.HashFromFile(localPath) is not ulong localHash)
        {
            return null;
        }

        ulong? remote = await HashRemoteCoverAsync(issue?.ImageUrl ?? fallbackImageUrl, cancellationToken).ConfigureAwait(false);
        return remote is ulong remoteHash ? CoverPerceptualHash.Similarity(localHash, remoteHash) : null;
    }

    private static async Task SaveCorrectedFactsAsync(int issueId, BookFacts facts, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken)
    {
        using PaperbunkrDbContext context = createDbContext();
        Issue? stored = await context.Issues.FirstOrDefaultAsync(i => i.Id == issueId, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(facts.Number))
        {
            stored.Number = facts.Number.Trim();
        }

        if (facts.Year is int year)
        {
            stored.Year = year;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private bool ShouldWrite(ScrapeField field, bool hasCurrentValue, bool hasNewValue)
    {
        if (!_settings.EnabledScrapeFields.Contains(field))
        {
            return false;
        }

        bool ignoreBlankValues = field == ScrapeField.Series || _settings.IgnoreBlankValues;
        if (ignoreBlankValues && !hasNewValue)
        {
            return false;
        }

        return _settings.OverwriteExisting || !hasCurrentValue;
    }

    private bool ShouldWrite(ScrapeField field, string? currentValue, string? newValue) =>
        ShouldWrite(field, !string.IsNullOrEmpty(currentValue), !string.IsNullOrEmpty(newValue));

    private static string BookLabel(Issue issue, string? number) => $"{issue.Series?.Name} #{number}";

    public static async Task<string> ResolveBookLabelAsync(Issue issue, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken = default)
    {
        (string? number, _) = await ResolveEffectiveNumberAndYearAsync(issue, createDbContext, cancellationToken).ConfigureAwait(false);
        return BookLabel(issue, number);
    }

    private static async Task<(string? Number, int? Year)> ResolveEffectiveNumberAndYearAsync(
        Issue issue, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken)
    {
        if (issue.Number is not null && issue.Year is not null)
        {
            return (issue.Number, issue.Year);
        }

        using PaperbunkrDbContext context = createDbContext();
        var proposals = await context.MetadataProposals.AsNoTracking()
            .Where(p => p.IssueId == issue.Id
                && (p.Field == MetadataProposalField.Number || p.Field == MetadataProposalField.Year)
                && (p.Status == MetadataProposalStatus.Accepted || p.Status == MetadataProposalStatus.Pending))
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var fromName = string.IsNullOrWhiteSpace(issue.FilePath) ? null : cYo.Projects.ComicRack.Engine.ComicNameInfo.FromFilePath(issue.FilePath);
        string? nameNumber = string.IsNullOrWhiteSpace(fromName?.Number) ? null : fromName.Number;
        string? nameYear = fromName is { Year: > 0 } ? fromName.Year.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        proposals.RemoveAll(p => p.Source == MetadataProposalSource.FilenameParser
            && (p.Field == MetadataProposalField.Number ? nameNumber : nameYear) is { } current
            && !string.Equals(p.ProposedValue, current, StringComparison.OrdinalIgnoreCase));

        string? number = issue.Number ?? BestProposedValue(proposals, MetadataProposalField.Number) ?? nameNumber;
        string? yearText = issue.Year?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? BestProposedValue(proposals, MetadataProposalField.Year) ?? nameYear;
        int? year = yearText is not null && int.TryParse(yearText, out int parsedYear) ? parsedYear : null;

        return (number, year);
    }

    private static string? BestProposedValue(List<MetadataProposal> proposals, MetadataProposalField field) =>
        proposals.FirstOrDefault(p => p.Field == field && p.Status == MetadataProposalStatus.Accepted)?.ProposedValue
        ?? proposals.FirstOrDefault(p => p.Field == field && p.Status == MetadataProposalStatus.Pending)?.ProposedValue;
}
