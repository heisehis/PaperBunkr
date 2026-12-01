using System.Linq;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class BookSeriesMaintenance
{
    public static void PruneIfEmpty(PaperbunkrDbContext context, int? bookSeriesId)
    {
        if (bookSeriesId is not int id)
        {
            return;
        }

        if (context.Books.Any(b => b.BookSeriesId == id))
        {
            return;
        }

        var series = context.BookSeries.Find(id);
        if (series is null)
        {
            return;
        }

        context.BookSeries.Remove(series);
        context.SaveChanges();
    }
}
