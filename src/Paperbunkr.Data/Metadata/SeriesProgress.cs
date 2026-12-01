using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public readonly record struct SeriesProgress(int ReadCount, int UnreadCount, DateTime? LastReadUtc)
{
    public static SeriesProgress Of(IEnumerable<Issue> issues, DateTime? lastEventUtc)
    {
        int read = 0;
        int unread = 0;
        DateTime? last = lastEventUtc;

        foreach (var issue in issues)
        {
            if (issue.OpenedTime is { } opened && (last is null || opened > last))
            {
                last = opened;
            }

            if (issue.IsPlaceholder)
            {
                continue;
            }

            if (issue.HasBeenRead())
            {
                read++;
            }
            else
            {
                unread++;
            }
        }

        return new SeriesProgress(read, unread, last);
    }

    public int? DaysSinceLastRead(DateTime nowUtc) =>
        LastReadUtc is { } last ? Math.Max(0, (int)Math.Floor((nowUtc - last).TotalDays)) : null;
}
