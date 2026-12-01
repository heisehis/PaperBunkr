using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists;

public static class SmartListEvaluation
{
    public static int MatchCount(PaperbunkrDbContext ctx, SmartList list) => list.TargetKind switch
    {
        SmartListTargetKind.Series => SeriesSmartListQueryBuilder.MatchCount(ctx, list),
        SmartListTargetKind.Novel => NovelSmartListQueryBuilder.MatchCount(ctx, list),
        _ => SmartListQueryBuilder.MatchCount(ctx, list),
    };
}
