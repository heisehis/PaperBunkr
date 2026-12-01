using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data;

public static class SeriesActivityLog
{
    public static void Record(PaperbunkrDbContext context, int seriesId, SeriesActivityEventKind kind, string detail, int? issueId = null)
    {
        context.SeriesActivityEvents.Add(new SeriesActivityEvent
        {
            SeriesId = seriesId,
            IssueId = issueId,
            Kind = kind,
            TimestampUtc = DateTime.UtcNow,
            Detail = detail,
        });
    }
}
