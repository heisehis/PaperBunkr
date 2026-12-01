using System.Collections.Generic;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Gcd;
using Paperbunkr.Data.ReadingLists;

namespace Paperbunkr.App.Services.EventMap;

public static class ContinuityStoryOrder
{
    public static IReadOnlyList<ContinuityOrderEntry> Compute(ContinuityMapData data)
    {
        var source = ContinuityMapBuilder.Build(data, ContinuityMapOptions.Default);
        var order = new List<ContinuityOrderEntry>();
        var seen = new HashSet<int>();
        foreach (var block in source.Blocks)
        {
            for (int r = block.FirstRow; r <= block.LastRow; r++)
            {
                int issueId = source.Rows[r].IssueId;
                if (seen.Add(issueId))
                {
                    order.Add(new ContinuityOrderEntry(issueId, string.IsNullOrWhiteSpace(block.Label) ? null : block.Label));
                }
            }
        }

        return order;
    }
}

public static class ContinuityListOrders
{
    public static IReadOnlyList<ContinuityOrderEntry> Compute(PaperbunkrDbContext context, int continuityId, ContinuityOrderKind kind)
    {
        if (kind == ContinuityOrderKind.PublicationOrder)
        {
            return ContinuityReadingListBuilder.PublicationOrder(context, continuityId);
        }

        using var gcd = GcdDataStore.TryOpen();
        var data = ContinuityMapLoader.LoadData(context, continuityId, gcd);
        return data is null ? new List<ContinuityOrderEntry>() : ContinuityStoryOrder.Compute(data);
    }
}
