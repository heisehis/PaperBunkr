using System;
using System.Collections.Generic;
using System.Threading;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class EntityIndexSync
{
    public const int CurrentVersion = 1;

    public static void SyncIssue(PaperbunkrDbContext context, int issueId) => EntityIndexBulk.Sync(context, new[] { issueId });

    public static void SyncIssues(PaperbunkrDbContext context, IEnumerable<int> issueIds, CancellationToken cancellationToken = default)
    {
        var ids = issueIds as IReadOnlyCollection<int> ?? new List<int>(issueIds);
        EntityIndexBulk.Sync(context, ids, cancellationToken);
    }

    public static bool NeedsRebuild(PaperbunkrDbContext context) => context.GetOrCreateAppSettings().EntityIndexVersion < CurrentVersion;

    public static void RebuildAll(PaperbunkrDbContext context, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        progress?.Report("Indexing characters, teams, locations and creators…");
        cancellationToken.ThrowIfCancellationRequested();
        EntityIndexBulk.Sync(context, issueIds: null, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        context.GetOrCreateAppSettings().EntityIndexVersion = CurrentVersion;
        context.SaveChanges();
    }
}
