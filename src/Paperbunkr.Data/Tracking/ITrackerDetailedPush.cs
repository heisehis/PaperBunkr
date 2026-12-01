using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tracking;

public interface ITrackerDetailedPush : ITrackerClassifiedPush
{
    Task<(bool Success, string? ErrorDetail)> PushEntryDetailedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken);

    async Task<TrackerOperationResult<bool>> ITrackerClassifiedPush.PushEntryClassifiedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken)
    {
        var (success, error) = await PushEntryDetailedAsync(context, link, payload, cancellationToken).ConfigureAwait(false);
        return success ? TrackerOperationResult<bool>.Success(true) : TrackerOperationClassifier.FromLegacyError<bool>(error);
    }
}

public interface ITrackerClassifiedPush
{
    Task<TrackerOperationResult<bool>> PushEntryClassifiedAsync(PaperbunkrDbContext context, TrackingLink link, TrackerPushPayload payload, CancellationToken cancellationToken);
}
