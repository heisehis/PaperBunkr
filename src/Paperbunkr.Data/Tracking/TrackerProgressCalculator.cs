using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.Tracking;

public static class TrackerProgressCalculator
{
    public static int? ComputeChapterProgress(IEnumerable<Issue> issues)
    {
        float? highest = issues
            .Where(i => i.HasBeenRead() || i.IsInProgress())
            .Select(i => i.NumberSortKey())
            .Max();

        return highest is float value ? (int)value : null;
    }

    public static int? ComputeVolumeProgress(IEnumerable<Issue> issues)
    {
        float? highest = issues
            .Where(i => i.HasBeenRead())
            .Select(i => i.VolumeSortKey())
            .Where(v => v is > 0 and < 1000)
            .Max();

        return highest is float value ? (int)value : null;
    }
}
