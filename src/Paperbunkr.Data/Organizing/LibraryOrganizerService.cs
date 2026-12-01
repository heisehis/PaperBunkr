using System.Text.Json;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Naming;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Organizing;

public delegate Task<(CollisionResolution Resolution, bool ApplyToAllRemaining)> InteractiveCollisionResolver(
    Issue incoming, string existingPath, CancellationToken cancellationToken);

public sealed class LibraryOrganizerService
{
    private readonly Func<string, IReadOnlyCollection<int>>? _resolveExcluded;
    private readonly OrganizeUndoLog? _undoLog;
    private readonly Action<string>? _sendToRecycleBin;
    private readonly Func<string, CancellationToken, Task>? _waitForFileSettled;

    public LibraryOrganizerService(
        Func<string, IReadOnlyCollection<int>>? resolveExcluded = null,
        OrganizeUndoLog? undoLog = null,
        Action<string>? sendToRecycleBin = null,
        Func<string, CancellationToken, Task>? waitForFileSettled = null)
    {
        _resolveExcluded = resolveExcluded;
        _undoLog = undoLog;
        _sendToRecycleBin = sendToRecycleBin;
        _waitForFileSettled = waitForFileSettled;
    }

    public Task<OrganizePlan> PlanAsync(IReadOnlyList<Issue> books, OrganizerProfile profile, Func<PaperbunkrDbContext> createDbContext) =>
        PlanCoreAsync(books, profile, createDbContext, restrictLibraryToSeriesIds: null, useExcludeRule: true);

    public Task<OrganizePlan> PreviewAsync(IReadOnlyList<Issue> sample, OrganizerProfile profile, Func<PaperbunkrDbContext> createDbContext) =>
        PlanCoreAsync(sample, profile, createDbContext, sample.Select(i => i.SeriesId).Distinct().ToList(), useExcludeRule: false);

    private async Task<OrganizePlan> PlanCoreAsync(
        IReadOnlyList<Issue> books, OrganizerProfile profile, Func<PaperbunkrDbContext> createDbContext,
        IReadOnlyCollection<int>? restrictLibraryToSeriesIds, bool useExcludeRule)
    {
        if (string.IsNullOrWhiteSpace(profile.BaseFolder))
        {
            throw new InvalidOperationException($"The organizer profile \"{profile.Name}\" has no base folder.");
        }

        IReadOnlyCollection<int> excludedIssueIds = useExcludeRule ? ResolveExcludedIssueIds(profile) : Array.Empty<int>();
        bool Mentions(string text) =>
            profile.FolderTemplate.Contains(text, StringComparison.OrdinalIgnoreCase) || profile.FileTemplate.Contains(text, StringComparison.OrdinalIgnoreCase);
        bool needsTags = Mentions("(series)") || Mentions("genre") || Mentions("tags");
        bool needsCustom = Mentions("custom");
        List<Issue> libraryBooks = await LoadLibraryBooksAsync(createDbContext, needsTags, needsCustom, restrictLibraryToSeriesIds).ConfigureAwait(false);

        var loadedById = libraryBooks.ToDictionary(b => b.Id);
        var aggregateCache = new Dictionary<(int SeriesId, string? Volume, string? Publisher), SeriesAggregate>();

        var context = new TemplateContext
        {
            MonthNames = profile.MonthNames.Count > 0 ? profile.MonthNames : FieldResolvers.DefaultMonthNames,
            EmptyData = profile.EmptyData,
        };
        IReadOnlyList<string> excludedFolders = profile.ExcludeFolders.Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
        IReadOnlyList<string> requiredTokens = profile.FailEmptyValues ? profile.FailedFields : Array.Empty<string>();

        var moves = new List<PlannedMove>();
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Issue issue in books)
        {
            if (excludedIssueIds.Contains(issue.Id) || string.IsNullOrEmpty(issue.FilePath)
                || excludedFolders.Any(folder => issue.FilePath.Contains(folder, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            Issue evaluated = loadedById.TryGetValue(issue.Id, out Issue? loaded) ? loaded : issue;
            string destination;
            try
            {
                context.Aggregate = GetOrBuildAggregate(evaluated, libraryBooks, aggregateCache);
                context.SeriesBooks = context.Aggregate.Books;
                context.EmptyTokens.Clear();
                destination = BuildDestinationPath(evaluated, issue.FilePath, profile, context);
            }
            catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException)
            {
                moves.Add(new PlannedMove(evaluated, issue.FilePath, issue.FilePath, false, Problem: ex.Message));
                continue;
            }

            if (requiredTokens.Count > 0 && context.EmptyTokens.Where(t => requiredTokens.Contains(t, StringComparer.OrdinalIgnoreCase)).Distinct().ToList() is { Count: > 0 } missing)
            {
                moves.Add(new PlannedMove(evaluated, issue.FilePath, issue.FilePath, false, SkipReason: $"required field(s) empty: {string.Join(", ", missing)}"));
                continue;
            }

            string fullSource = Path.GetFullPath(issue.FilePath);
            string fullDestination = Path.GetFullPath(destination);
            bool sameFile = string.Equals(fullSource, fullDestination, StringComparison.OrdinalIgnoreCase);
            bool alreadyInPlace = string.Equals(fullSource, fullDestination, StringComparison.Ordinal);
            bool isCollision = !sameFile && File.Exists(destination);
            if (!claimed.Add(fullDestination) && !alreadyInPlace)
            {
                isCollision = true;
            }

            moves.Add(new PlannedMove(evaluated, issue.FilePath, destination, isCollision, alreadyInPlace));
        }

        return new OrganizePlan(moves);
    }

    private static async Task<List<Issue>> LoadLibraryBooksAsync(
        Func<PaperbunkrDbContext> createDbContext, bool includeTags, bool includeCustom, IReadOnlyCollection<int>? seriesIds)
    {
        using PaperbunkrDbContext context = createDbContext();
        IQueryable<Issue> query = context.Issues.AsNoTracking().Include(i => i.Series).Include(i => i.MetadataProposals);
        if (seriesIds is not null)
        {
            query = query.Where(i => seriesIds.Contains(i.SeriesId));
        }

        if (includeTags)
        {
            query = query.Include(i => i.Tags);
        }

        if (includeCustom)
        {
            query = query.Include(i => i.CustomValues);
        }

        return await query.ToListAsync().ConfigureAwait(false);
    }

    private static SeriesAggregate GetOrBuildAggregate(
        Issue issue,
        IReadOnlyList<Issue> libraryBooks,
        Dictionary<(int SeriesId, string? Volume, string? Publisher), SeriesAggregate> cache)
    {
        var key = (SeriesId: issue.SeriesId, Volume: issue.EffectiveVolume(), Publisher: issue.Publisher);
        if (cache.TryGetValue(key, out SeriesAggregate? cached))
        {
            return cached;
        }

        List<Issue> candidates = libraryBooks
            .Where(b => b.SeriesId == issue.SeriesId
                && string.Equals(b.EffectiveVolume(), key.Volume, StringComparison.Ordinal)
                && string.Equals(b.Publisher, key.Publisher, StringComparison.Ordinal))
            .ToList();

        if (candidates.All(b => b.Id != issue.Id))
        {
            candidates.Add(issue);
        }

        Issue earliest = FindEarliestBook(issue, candidates);
        Issue last = FindLastBook(issue, candidates);

        var aggregate = new SeriesAggregate(
            earliest.EffectiveYear(),
            earliest.Month,
            last.EffectiveYear(),
            last.Month,
            earliest.EffectiveNumber(),
            last.EffectiveNumber(),
            last,
            candidates);

        cache[key] = aggregate;
        return aggregate;
    }

    private static Issue FindEarliestBook(Issue book, IReadOnlyList<Issue> candidates)
    {
        Issue best = book;

        foreach (Issue b in candidates)
        {
            int bestYear = best.EffectiveYear() ?? -1;
            int bYear = b.EffectiveYear() ?? -1;

            if (bestYear == -1 && bYear != 1)
            {
                best = b;
            }

            bestYear = best.EffectiveYear() ?? -1;
            if (bYear != -1 && bYear < bestYear)
            {
                best = b;
            }

            bestYear = best.EffectiveYear() ?? -1;
            int bMonth = b.Month ?? -1;
            if (bYear == bestYear && bMonth != -1)
            {
                int bestMonth = best.Month ?? -1;
                if (bestMonth == -1)
                {
                    best = b;
                }
                else if (bMonth < bestMonth)
                {
                    best = b;
                }
                else if (bMonth == bestMonth)
                {
                    if (string.CompareOrdinal(b.EffectiveNumber() ?? string.Empty, best.EffectiveNumber() ?? string.Empty) < 0)
                    {
                        best = b;
                    }
                }
            }
        }

        return best;
    }

    private static Issue FindLastBook(Issue book, IReadOnlyList<Issue> candidates)
    {
        Issue best = book;

        foreach (Issue b in candidates)
        {
            bool bestIsDigit = int.TryParse(best.EffectiveNumber(), out int bestValue);
            if (!bestIsDigit)
            {
                best = b;
                continue;
            }

            if (int.TryParse(b.EffectiveNumber(), out int bValue) && bestValue < bValue)
            {
                best = b;
            }
        }

        return best;
    }

    private const int MaxWindowsPathLength = 259;

    private string BuildDestinationPath(Issue issue, string sourcePath, OrganizerProfile profile, TemplateContext context)
    {
        string folderPath;
        if (profile.UseFolder)
        {
            string folderPart = Sanitizer.SanitizePath(TemplateEvaluator.Evaluate(profile.FolderTemplate, issue, context), profile.EmptyFolder);
            foreach (string segment in folderPart.Split(Path.DirectorySeparatorChar))
            {
                if (Sanitizer.IsReservedDeviceName(segment))
                {
                    throw new InvalidOperationException($"The folder name \"{segment}\" is reserved by Windows and cannot be created.");
                }
            }

            folderPath = Path.Combine(profile.BaseFolder, folderPart);

            string fullBase = Path.GetFullPath(profile.BaseFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullFolder = Path.GetFullPath(folderPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(fullFolder, fullBase, StringComparison.OrdinalIgnoreCase)
                && !fullFolder.StartsWith(fullBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"The templates produced a path outside the base folder: {folderPath}");
            }
        }
        else
        {
            folderPath = Path.GetDirectoryName(sourcePath) ?? string.Empty;
        }

        string fileName;
        if (profile.UseFileName)
        {
            string filePart = Sanitizer.SanitizeSegment(TemplateEvaluator.Evaluate(profile.FileTemplate, issue, context));
            if (filePart.Length == 0)
            {
                throw new InvalidOperationException("The file template produced an empty file name for this comic.");
            }

            if (Sanitizer.IsReservedDeviceName(filePart))
            {
                throw new InvalidOperationException($"The file name \"{filePart}\" is reserved by Windows and cannot be created.");
            }

            fileName = filePart + Path.GetExtension(sourcePath);
        }
        else
        {
            fileName = Path.GetFileName(sourcePath);
        }

        string destination = Path.Combine(folderPath, fileName);
        if (OperatingSystem.IsWindows() && Path.GetFullPath(destination).Length > MaxWindowsPathLength)
        {
            throw new InvalidOperationException($"The new path is {Path.GetFullPath(destination).Length} characters, over the {MaxWindowsPathLength} Windows allows: {destination}");
        }

        return destination;
    }

    private IReadOnlyCollection<int> ResolveExcludedIssueIds(OrganizerProfile profile)
    {
        if (_resolveExcluded is null || string.IsNullOrEmpty(profile.ExcludeRuleJson))
        {
            return Array.Empty<int>();
        }

        return _resolveExcluded(profile.ExcludeRuleJson);
    }

    public async Task<OrganizeResult> ExecuteAsync(
        OrganizePlan plan,
        OrganizerProfile profile,
        bool isInteractive,
        InteractiveCollisionResolver? interactiveResolver,
        Func<PaperbunkrDbContext> createDbContext,
        Action<int, int, string?>? reportProgress = null,
        CancellationToken cancellationToken = default)
    {
        var state = new RunState
        {
            BatchId = profile.Mode == OrganizerMode.Move ? _undoLog?.BeginBatch(profile.Name, profile.BaseFolder) ?? 0 : 0,
        };
        return await ExecuteCoreAsync(plan, profile, isInteractive, interactiveResolver, createDbContext, reportProgress, cancellationToken, state).ConfigureAwait(false);
    }

    private sealed class RunState
    {
        public int BatchId { get; init; }

        public bool ApplyToAll { get; set; }

        public CollisionResolution Sticky { get; set; } = CollisionResolution.Skip;

        public HashSet<string> Claimed { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<OrganizeResult> ExecuteCoreAsync(
        OrganizePlan plan,
        OrganizerProfile profile,
        bool isInteractive,
        InteractiveCollisionResolver? interactiveResolver,
        Func<PaperbunkrDbContext> createDbContext,
        Action<int, int, string?>? reportProgress,
        CancellationToken cancellationToken,
        RunState state)
    {
        var result = new OrganizeResult();

        int total = plan.Moves.Count;
        for (int i = 0; i < total; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PlannedMove move = plan.Moves[i];
            reportProgress?.Invoke(i, total, move.Issue.EffectiveTitle() ?? Path.GetFileName(move.SourcePath));

            if (move.Problem is not null)
            {
                result.Failed.Add((move, move.Problem));
                continue;
            }

            if (move.SkipReason is not null)
            {
                result.Skipped.Add(move);
                continue;
            }

            if (move.IsAlreadyInPlace)
            {
                state.Claimed.Add(Path.GetFullPath(move.DestinationPath));
                result.AlreadyInPlace.Add(move);
                continue;
            }

            try
            {
                string destination = move.DestinationPath;

                bool sameFile = string.Equals(Path.GetFullPath(move.SourcePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase);
                bool collides = !sameFile && (File.Exists(destination) || state.Claimed.Contains(Path.GetFullPath(destination)));

                if (collides)
                {
                    CollisionResolution resolution;
                    if (state.ApplyToAll)
                    {
                        resolution = state.Sticky;
                    }
                    else if (isInteractive && interactiveResolver is not null)
                    {
                        (resolution, bool applyAll) = await interactiveResolver(move.Issue, destination, cancellationToken).ConfigureAwait(false);
                        if (applyAll)
                        {
                            state.ApplyToAll = true;
                            state.Sticky = resolution;
                        }
                    }
                    else
                    {
                        resolution = profile.AutomationCollisionPolicy switch
                        {
                            AutomationCollisionPolicy.Skip => CollisionResolution.Skip,
                            AutomationCollisionPolicy.Overwrite => CollisionResolution.Replace,
                            _ => CollisionResolution.Rename,
                        };
                    }

                    if (resolution == CollisionResolution.Skip)
                    {
                        result.Skipped.Add(move);
                        continue;
                    }

                    if (resolution == CollisionResolution.Rename)
                    {
                        destination = CreateRenamedPath(destination, state.Claimed);
                    }
                    else if (resolution == CollisionResolution.Replace)
                    {
                        DisposeOfReplacedFile(destination, move.Issue.Id, profile.Mode, createDbContext, result);
                    }
                }

                state.Claimed.Add(Path.GetFullPath(destination));
                if (_waitForFileSettled is not null && profile.Mode != OrganizerMode.Simulate)
                {
                    await _waitForFileSettled(move.SourcePath, cancellationToken).ConfigureAwait(false);
                }

                await PerformMoveAsync(move.Issue, move.SourcePath, destination, profile.Mode, createDbContext, cancellationToken).ConfigureAwait(false);

                if (profile.Mode == OrganizerMode.Move)
                {
                    RecordUndoBestEffort(state.BatchId, move.SourcePath, destination);

                    if (profile.RemoveEmptyFolders && !string.IsNullOrWhiteSpace(profile.BaseFolder))
                    {
                        RemoveEmptyFoldersUpward(Path.GetDirectoryName(move.SourcePath), profile.BaseFolder);
                    }
                }

                result.Succeeded.Add(move with { DestinationPath = destination });
            }
            catch (Exception ex)
            {
                result.Failed.Add((move, ex.Message));
            }
        }

        reportProgress?.Invoke(total, total, null);
        return result;
    }


    public async Task<IReadOnlyList<ProfilePlan>> PlanManyAsync(
        IReadOnlyList<Issue> books, IReadOnlyList<OrganizerProfile> profiles, Func<PaperbunkrDbContext> createDbContext)
    {
        var plans = new List<ProfilePlan>();
        foreach (OrganizerProfile profile in profiles)
        {
            plans.Add(new ProfilePlan(profile, await PlanAsync(books, profile, createDbContext).ConfigureAwait(false)));
        }

        if (profiles.Count < 2)
        {
            return plans;
        }

        static bool CanPlace(PlannedMove m) => m.Problem is null && m.SkipReason is null;

        var winner = new Dictionary<int, int>();
        for (int i = 0; i < plans.Count; i++)
        {
            if (plans[i].Profile.Mode == OrganizerMode.Copy)
            {
                continue;
            }

            foreach (PlannedMove move in plans[i].Plan.Moves.Where(CanPlace))
            {
                winner[move.Issue.Id] = i;
            }
        }

        for (int i = 0; i < plans.Count; i++)
        {
            if (plans[i].Profile.Mode == OrganizerMode.Copy)
            {
                continue;
            }

            int index = i;
            var moves = plans[i].Plan.Moves.Select(m =>
                CanPlace(m) && winner.TryGetValue(m.Issue.Id, out int w) && w != index
                    ? m with { IsCollision = false, IsAlreadyInPlace = false, SkipReason = $"the book is moved by a later profile ({plans[w].Profile.Name})" }
                    : m).ToList();
            plans[i] = plans[i] with { Plan = new OrganizePlan(moves) };
        }

        return plans;
    }

    public async Task<IReadOnlyList<ProfileResult>> ExecuteManyAsync(
        IReadOnlyList<ProfilePlan> plans,
        bool isInteractive,
        InteractiveCollisionResolver? interactiveResolver,
        Func<PaperbunkrDbContext> createDbContext,
        Action<int, int, string?>? reportProgress = null,
        CancellationToken cancellationToken = default)
    {
        List<OrganizerProfile> moveProfiles = plans.Select(p => p.Profile).Where(p => p.Mode == OrganizerMode.Move).ToList();
        var bases = moveProfiles.Select(p => p.BaseFolder).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var state = new RunState
        {
            BatchId = moveProfiles.Count > 0
                ? _undoLog?.BeginBatch(string.Join(", ", moveProfiles.Select(p => p.Name)), bases.Count == 1 ? bases[0] : null) ?? 0
                : 0,
        };

        List<ProfilePlan> ordered = plans.Where(p => p.Profile.Mode == OrganizerMode.Copy).Concat(plans.Where(p => p.Profile.Mode != OrganizerMode.Copy)).ToList();
        int grandTotal = ordered.Sum(p => p.Plan.Moves.Count);
        int offset = 0;
        var results = new List<ProfileResult>();
        foreach (ProfilePlan item in ordered)
        {
            int start = offset;
            OrganizeResult result = await ExecuteCoreAsync(
                item.Plan, item.Profile, isInteractive, interactiveResolver, createDbContext,
                (done, _, label) => reportProgress?.Invoke(start + done, grandTotal, label),
                cancellationToken, state).ConfigureAwait(false);
            results.Add(new ProfileResult(item.Profile, result));
            offset += item.Plan.Moves.Count;
        }

        return results;
    }

    public async Task<UndoResult> UndoLastOrganizeAsync(Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken = default)
    {
        if (_undoLog is null)
        {
            return new UndoResult(0, 0, Array.Empty<string>());
        }

        IReadOnlyList<OrganizeMove> entries = _undoLog.GetLastBatch();
        if (entries.Count == 0)
        {
            return new UndoResult(0, 0, Array.Empty<string>());
        }

        int reversed = 0;
        var errors = new List<string>();
        string? batchBaseFolder = _undoLog.GetBatchBaseFolder(entries[0].BatchId);

        foreach (OrganizeMove entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (!File.Exists(entry.NewPath))
                {
                    errors.Add($"{Path.GetFileName(entry.NewPath)}: no longer at its organized location - skipped.");
                    continue;
                }

                bool caseOnlyChange = string.Equals(entry.OldPath, entry.NewPath, StringComparison.OrdinalIgnoreCase);
                if (!caseOnlyChange && File.Exists(entry.OldPath))
                {
                    errors.Add($"{Path.GetFileName(entry.NewPath)}: original location is occupied again - skipped.");
                    continue;
                }

                string? originalDirectory = Path.GetDirectoryName(entry.OldPath);
                if (!string.IsNullOrEmpty(originalDirectory))
                {
                    Directory.CreateDirectory(originalDirectory);
                }

                File.Move(entry.NewPath, entry.OldPath, overwrite: false);

                using (PaperbunkrDbContext context = createDbContext())
                {
                    Issue? tracked = await context.Issues.FirstOrDefaultAsync(i => i.FilePath == entry.NewPath, cancellationToken).ConfigureAwait(false);
                    if (tracked is not null)
                    {
                        tracked.FilePath = entry.OldPath;
                        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    }
                }

                reversed++;

                if (!string.IsNullOrWhiteSpace(batchBaseFolder))
                {
                    RemoveEmptyFoldersUpward(Path.GetDirectoryName(entry.NewPath), batchBaseFolder);
                }
            }
            catch (Exception ex)
            {
                errors.Add($"{Path.GetFileName(entry.NewPath)}: {ex.Message}");
            }
        }

        _undoLog.MarkBatchReverted(entries[0].BatchId);

        return new UndoResult(reversed, errors.Count, errors);
    }

    private static string CreateRenamedPath(string path, ISet<string> claimed)
    {
        string? directory = Path.GetDirectoryName(path);
        string extension = Path.GetExtension(path);
        string baseName = ExistingSuffixRegex().Replace(Path.GetFileNameWithoutExtension(path), string.Empty);

        for (int i = 1; i <= 100; i++)
        {
            string candidate = Path.Combine(directory ?? string.Empty, $"{baseName} ({i}){extension}");
            if (!File.Exists(candidate) && !claimed.Contains(Path.GetFullPath(candidate)))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"Could not find a free renamed path for '{path}' after 100 attempts.");
    }

    private static readonly Regex ExistingSuffixRegexInstance = new(@" \(\d+\)$", RegexOptions.Compiled);

    private static Regex ExistingSuffixRegex() => ExistingSuffixRegexInstance;

    private void DisposeOfReplacedFile(string path, int movingIssueId, OrganizerMode mode, Func<PaperbunkrDbContext> createDbContext, OrganizeResult result)
    {
        if (mode == OrganizerMode.Simulate)
        {
            return;
        }

        if (File.Exists(path))
        {
            if (_sendToRecycleBin is not null)
            {
                _sendToRecycleBin(path);
                if (File.Exists(path))
                {
                    throw new IOException($"Could not move the existing file to the Recycle Bin: {path}");
                }
            }
            else
            {
                File.Delete(path);
            }
        }

        using PaperbunkrDbContext context = createDbContext();
        List<Issue> orphaned = context.Issues.Where(i => i.FilePath == path && i.Id != movingIssueId).ToList();
        if (orphaned.Count > 0)
        {
            foreach (Issue issue in orphaned)
            {
                issue.FilePath = null;
                result.ReplacedIssueIds.Add(issue.Id);
            }

            context.SaveChanges();
        }
    }

    private static async Task PerformMoveAsync(
        Issue issue, string source, string destination, OrganizerMode mode, Func<PaperbunkrDbContext> createDbContext, CancellationToken cancellationToken)
    {
        if (mode == OrganizerMode.Simulate)
        {
            return;
        }

        string? destinationDirectory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        if (mode == OrganizerMode.Move)
        {
            File.Move(source, destination, overwrite: false);
        }
        else
        {
            File.Copy(source, destination, overwrite: false);
        }

        if (mode == OrganizerMode.Move)
        {
            try
            {
                using PaperbunkrDbContext context = createDbContext();
                Issue? tracked = await context.Issues.FindAsync(new object[] { issue.Id }, cancellationToken).ConfigureAwait(false);
                if (tracked is not null)
                {
                    tracked.FilePath = destination;
                    await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                try
                {
                    File.Move(destination, source, overwrite: false);
                }
                catch (Exception moveBack)
                {
                    throw new IOException(
                        $"The file was moved to '{destination}' but the library could not be updated ({ex.Message}) and moving it back failed ({moveBack.Message}).", ex);
                }

                throw new IOException($"The library could not be updated ({ex.Message}); the file was moved back to '{source}'.", ex);
            }
        }
    }

    private static void RemoveEmptyFoldersUpward(string? directory, string baseFolder)
    {
        string normalizedBase = Path.GetFullPath(baseFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        while (!string.IsNullOrEmpty(directory))
        {
            string fullDirectory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(fullDirectory, normalizedBase, StringComparison.OrdinalIgnoreCase)
                || !fullDirectory.StartsWith(normalizedBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (!Directory.Exists(fullDirectory) || Directory.EnumerateFileSystemEntries(fullDirectory).Any())
            {
                break;
            }

            try
            {
                Directory.Delete(fullDirectory);
            }
            catch (IOException)
            {
                break;
            }
            catch (UnauthorizedAccessException)
            {
                break;
            }

            directory = Path.GetDirectoryName(fullDirectory);
        }
    }

    private void RecordUndoBestEffort(int batchId, string oldPath, string newPath)
    {
        if (_undoLog is null)
        {
            return;
        }

        try
        {
            _undoLog.Record(batchId, oldPath, newPath);
        }
        catch (Exception)
        {
        }
    }
}
