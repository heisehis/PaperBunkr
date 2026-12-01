using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tracking;

public interface ITrackerAdapter
{
    TrackingService Service { get; }

    Task<bool> PushEntryAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken);

    Task<TrackerRemoteEntry?> GetEntryAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken);

    async Task<TrackerOperationResult<TrackerRemoteEntry>> GetEntryOutcomeAsync(PaperbunkrDbContext context, TrackingLink link, CancellationToken cancellationToken)
    {
        var entry = await GetEntryAsync(context, link, cancellationToken).ConfigureAwait(false);
        return entry is null
            ? TrackerOperationResult<TrackerRemoteEntry>.Permanent("Could not verify remote progress.")
            : TrackerOperationResult<TrackerRemoteEntry>.Success(entry);
    }
}

public sealed record TrackerPushPayload(ReadingStatus Status, int? ChapterProgress, decimal? Score = null, DateOnly? FinishDate = null, bool UpdateScore = false, bool UpdateFinishDate = false, int? VolumeProgress = null);

public sealed record TrackerRemoteEntry(ReadingStatus Status, int? ChapterProgress, decimal? Score = null, DateOnly? FinishDate = null);
