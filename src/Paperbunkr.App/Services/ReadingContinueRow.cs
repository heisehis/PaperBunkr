using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services;

public sealed record ContinueCandidate(int ListId, int ReadCount, int OwnedUnreadCount, DateTime? LastActivityUtc);

public static class ReadingContinueRow
{
    public const int MaxCards = 8;

    public static IReadOnlyList<int> Select(IEnumerable<ContinueCandidate> candidates) =>
        candidates
            .Where(c => c.ReadCount > 0 && c.OwnedUnreadCount > 0)
            .OrderByDescending(c => c.LastActivityUtc ?? DateTime.MinValue)
            .ThenBy(c => c.ListId)
            .Take(MaxCards)
            .Select(c => c.ListId)
            .ToList();
}
