namespace Paperbunkr.Data.ReadingLists.Matching;

public static class ReadingListSourceKeys
{
    public static int FillMissing(PaperbunkrDbContext context)
    {
        var incomplete = context.ReadingListItemSources.Where(s => s.SeriesKey == "").ToList();
        foreach (var source in incomplete)
        {
            source.SeriesKey = SeriesKeys.Of(source.Series);
            source.NumberKey = IssueNumberKey.Of(source.Number);
        }

        if (incomplete.Count > 0)
        {
            context.SaveChanges();
        }

        return incomplete.Count;
    }
}
