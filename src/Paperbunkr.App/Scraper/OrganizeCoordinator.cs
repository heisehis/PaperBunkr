using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Organizing;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Scraper;

public sealed class OrganizeCoordinator(
    NativePluginModalHostViewModel modalHost,
    Func<PaperbunkrDbContext> createContext,
    IActivityService activity,
    Action<int>? enqueueWriteBack = null,
    Func<OrganizePlanSummary, IReadOnlyList<OrganizerProfile>, Task<bool>>? confirmPlan = null,
    string? reportFolder = null,
    Func<IReadOnlyList<ProfileResult>, string?, Task>? showResult = null)
{
    private readonly LibraryOrganizerService _service = CreateService(createContext);

    public OrganizerProfileStore Profiles { get; } = new(createContext);

    public static LibraryOrganizerService CreateService(Func<PaperbunkrDbContext> createContext) =>
        new(ResolveExcludedIds, new OrganizeUndoLog(createContext), path => RecycleBinHelper.SendToRecycleBin(path), Services.FileWriteBackCoordinator.WaitForSettledAsync);

    private static IReadOnlyCollection<int> ResolveExcludedIds(string ruleJson)
    {
        try
        {
            var rule = JsonSerializer.Deserialize<PluginConditionGroup>(ruleJson);
            return rule is null ? Array.Empty<int>() : new PaperbunkrRulesEngine().Evaluate(rule).Select(i => i.Id).ToHashSet();
        }
        catch (JsonException)
        {
            return Array.Empty<int>();
        }
    }

    public const string NoProfilesMessage = "Create an organizer profile under Preferences → Organize & scrape first.";

    public async Task<string> OrganizeIssuesAsync(IReadOnlyList<int> issueIds, CancellationToken cancellationToken = default)
    {
        var profiles = Profiles.GetAll();
        if (profiles.Count == 0)
        {
            return NoProfilesMessage;
        }

        IReadOnlyList<OrganizerProfile>? chosen;
        try
        {
            chosen = profiles.Count == 1
                ? profiles
                : await modalHost.ShowAsync<IReadOnlyList<OrganizerProfile>?>(resolve => new ProfileSelectDialogView { DataContext = new ProfileSelectDialogViewModel(profiles, resolve) });
        }
        catch (OperationCanceledException)
        {
            return "Organize cancelled.";
        }
        if (chosen is not { Count: > 0 })
        {
            return "Organize cancelled.";
        }

        return await RunAsync(issueIds, chosen, isInteractive: true, cancellationToken);
    }

    public Task<string> OrganizeLibraryAsync(int profileId, CancellationToken cancellationToken, IActivityJobHandle? existingJob = null) =>
        OrganizeLibraryAsync(new[] { profileId }, cancellationToken, existingJob);

    public async Task<string> OrganizeLibraryAsync(IReadOnlyList<int> profileIds, CancellationToken cancellationToken, IActivityJobHandle? existingJob = null)
    {
        var chosen = profileIds.Select(Profiles.Get).OfType<OrganizerProfile>().ToList();
        if (chosen.Count == 0)
        {
            return "The automatic organize profile no longer exists.";
        }

        List<int> ids;
        using (var context = createContext())
        {
            ids = context.Issues.Where(i => i.FilePath != null).Select(i => i.Id).ToList();
        }

        return await RunAsync(ids, chosen, isInteractive: false, cancellationToken, existingJob);
    }

    private async Task<string> RunAsync(IReadOnlyList<int> issueIds, IReadOnlyList<OrganizerProfile> profiles, bool isInteractive, CancellationToken cancellationToken, IActivityJobHandle? existingJob = null)
    {
        foreach (var profile in profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.BaseFolder))
            {
                return $"Choose a base folder for the profile \"{profile.Name}\" first.";
            }
        }

        List<string> watchedFolders;
        using (var watchedContext = createContext())
        {
            watchedFolders = watchedContext.WatchedFolders.Select(w => w.Path).ToList();
        }

        var unsafeCopies = OrganizerSafety.CopiesIntoWatchedFolders(profiles, watchedFolders);
        if (unsafeCopies.Count > 0)
        {
            return OrganizerSafety.Describe(unsafeCopies);
        }

        var profileLabel = profiles.Count == 1 ? profiles[0].Name : $"{profiles.Count} profiles";

        List<Issue> books = await Task.Run(() =>
        {
            using var context = createContext();
            return context.Issues.Include(i => i.Series).Where(i => issueIds.Contains(i.Id) && i.FilePath != null).ToList();
        }, cancellationToken);

        if (books.Count == 0)
        {
            return "Nothing to organize.";
        }

        using var owned = existingJob is null
            ? activity.StartJob(ActivityJobKind.Import, $"Organizing {books.Count} comic{(books.Count == 1 ? string.Empty : "s")} ({profileLabel})",
                cancellable: true, trigger: isInteractive ? ActivityTrigger.Manual : ActivityTrigger.Scheduled,
                startQueued: HeavyJobLane.Shared.WouldWait)
            : null;
        var job = existingJob ?? owned!;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, job.CancellationToken);

        try
        {
            using var laneSlot = HeavyJobLane.Activate(await HeavyJobLane.Shared.EnterAsync(isInteractive, linked.Token));
            owned?.Begin();

            var plans = await Task.Run(() => _service.PlanManyAsync(books, profiles, createContext), linked.Token).ConfigureAwait(false);

            var preview = OrganizePlanSummary.From(plans);
            bool simulationOnly = profiles.All(p => p.Mode == OrganizerMode.Simulate);
            if (isInteractive && (preview.HasWork || simulationOnly))
            {
                var proceed = await (confirmPlan ?? ShowPreviewAsync)(preview, profiles).ConfigureAwait(false);
                if (simulationOnly)
                {
                    var simulated = SimulationSummary(preview, OrganizeReport.TrySave(OrganizeReport.FromPlans(plans), reportFolder));
                    owned?.Succeed(simulated, itemsProcessed: preview.Moving, itemsFailed: preview.Problems);
                    return simulated;
                }

                if (!proceed)
                {
                    owned?.Fail("Organize cancelled at the preview - nothing was moved.");
                    return "Organize cancelled.";
                }
            }

            var results = await Task.Run(() => _service.ExecuteManyAsync(
                plans, isInteractive,
                isInteractive ? (incoming, existingPath, ct) => ShowCollisionAsync(incoming, existingPath) : null,
                createContext,
                (done, total, label) => job.Report(done, total, label),
                linked.Token), linked.Token).ConfigureAwait(false);

            if (enqueueWriteBack is not null)
            {
                foreach (var moved in results.Where(r => r.Profile.Mode == OrganizerMode.Move).SelectMany(r => r.Result.Succeeded))
                {
                    enqueueWriteBack(moved.Issue.Id);
                }
            }

            var summary = SummarizeAll(results);
            var notice = UnwrittenNotice(results);
            if (notice is not null)
            {
                summary += $" {notice}";
            }

            if (results.Any(r => r.Result.Failed.Count > 0 || r.Result.Skipped.Count > 0))
            {
                if (OrganizeReport.TrySave(OrganizeReport.FromResults(results), reportFolder) is { } reportPath)
                {
                    summary += $" Full report: {reportPath}";
                }
            }

            owned?.Succeed(summary, itemsProcessed: results.Sum(r => r.Result.Succeeded.Count), itemsFailed: results.Sum(r => r.Result.Failed.Count));

            if (isInteractive && showResult is not null && results.Any(r => r.Profile.Mode != OrganizerMode.Simulate))
            {
                await showResult(results, notice).ConfigureAwait(false);
            }

            return summary;
        }
        catch (OperationCanceledException)
        {
            owned?.Fail("Organize cancelled.");
            return "Organize cancelled.";
        }
        catch (Exception ex) when (owned is not null)
        {
            var message = $"Organize failed: {ex.Message}";
            owned.Fail(message, ex: ex);
            return message;
        }
    }

    public const string WritingOffNotice = "Tags and other details were not written into the comic files, so another copy of Paperbunkr will not see them. Turn on Preferences → Advanced → Write metadata changes into comic files, then use Write Now.";

    public const string WritingManualNotice = "Tags and other details are not written into the comic files automatically. Use Preferences → Advanced → Write Now before moving these files elsewhere.";

    private string? UnwrittenNotice(IReadOnlyList<ProfileResult> results)
    {
        if (!results.Any(r => r.Profile.Mode != OrganizerMode.Simulate && r.Result.Succeeded.Count > 0))
        {
            return null;
        }

        using var context = createContext();
        var settings = context.GetOrCreateAppSettings();
        return !settings.WriteMetadataToFiles ? WritingOffNotice
            : !settings.WriteMetadataAutomatically ? WritingManualNotice
            : null;
    }

    internal static string SummarizeAll(IReadOnlyList<ProfileResult> results) =>
        results.Count == 1
            ? Summarize(results[0].Profile.Mode, results[0].Result)
            : string.Join(" | ", results.Select(r => $"{r.Profile.Name}: {Summarize(r.Profile.Mode, r.Result)}"));

    internal static string Summarize(OrganizerMode mode, OrganizeResult result)
    {
        var verb = mode switch { OrganizerMode.Copy => "Copied", OrganizerMode.Simulate => "Would organize", _ => "Organized" };
        var parts = new List<string> { $"{verb} {result.Succeeded.Count} comic{(result.Succeeded.Count == 1 ? string.Empty : "s")}" };
        if (result.AlreadyInPlace.Count > 0)
        {
            parts.Add($"{result.AlreadyInPlace.Count} already in place");
        }

        if (result.Skipped.Count > 0)
        {
            parts.Add($"{result.Skipped.Count} skipped");
        }

        if (result.ReplacedIssueIds.Count > 0)
        {
            parts.Add($"{result.ReplacedIssueIds.Count} library entr{(result.ReplacedIssueIds.Count == 1 ? "y" : "ies")} lost the file that was replaced (it is in the Recycle Bin)");
        }

        if (result.Failed.Count > 0)
        {
            var reasons = result.Failed.Take(3).Select(f => $"{Describe(f.Move)}: {f.Error}");
            var more = result.Failed.Count > 3 ? $" (and {result.Failed.Count - 3} more)" : string.Empty;
            parts.Add($"{result.Failed.Count} failed - {string.Join("; ", reasons)}{more}");
        }

        return string.Join("; ", parts) + ".";
    }

    private static string Describe(PlannedMove move) => $"{move.Issue.Series?.Name} #{move.Issue.Number}".Trim() is { Length: > 2 } label ? label : Path.GetFileName(move.SourcePath);

    internal static string SimulationSummary(OrganizePlanSummary preview, string? reportPath)
    {
        var text = $"Simulation: {preview.Moving} would be processed, {preview.AlreadyInPlace} already in place, {preview.Skipped} skipped, {preview.Problems} would fail. Nothing was moved.";
        return reportPath is null ? text : $"{text} Full report: {reportPath}";
    }

    public Task ShowResultAsync(IReadOnlyList<ProfileResult> results, string? notice = null) =>
        modalHost.ShowAsync<bool>(resolve => new OrganizeResultDialogView
        {
            DataContext = new OrganizeResultDialogViewModel(results, () => _service.UndoLastOrganizeAsync(createContext), () => resolve(true), notice),
        });

    private static ConflictFacts ExistingFacts(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return new ConflictFacts(Path.GetFileName(path), info.Exists ? info.Length : null, null, info.Exists ? info.LastWriteTime : null, info.Extension);
        }
        catch (IOException)
        {
            return new ConflictFacts(Path.GetFileName(path), null, null, null, Path.GetExtension(path));
        }
    }

    private Task<bool> ShowPreviewAsync(OrganizePlanSummary summary, IReadOnlyList<OrganizerProfile> profiles) =>
        modalHost.ShowAsync<bool>(resolve => new OrganizePreviewDialogView { DataContext = new OrganizePreviewDialogViewModel(summary, profiles, resolve) });

    private Task<(CollisionResolution Resolution, bool ApplyToAllRemaining)> ShowCollisionAsync(Issue incoming, string existingPath) =>
        modalHost.ShowAsync<(CollisionResolution, bool)>(resolve => new FileConflictDialogView
        {
            DataContext = new FileConflictDialogViewModel($"{incoming.Series?.Name} #{incoming.Number}", Path.GetFileName(existingPath), existingPath, resolve)
            {
                Incoming = new ConflictFacts($"{incoming.Series?.Name} #{incoming.Number}", incoming.FileSize, incoming.PageCount, incoming.FileModifiedTime, Path.GetExtension(incoming.FilePath)),
                Existing = ExistingFacts(existingPath),
            },
        });
}
