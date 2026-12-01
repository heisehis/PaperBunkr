using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists.Matching;

namespace Paperbunkr.Data.ReadingLists;

public static class ReadingListMatcher
{
    public static Issue? FindExisting(
        PaperbunkrDbContext context, string seriesName, string number, string? volume = null, int? year = null, string? format = null)
    {
        int? id = ReadingListResolver.FindExisting(context, [new ComicReference(seriesName, number, volume, year, format)])[0];
        return id is null
            ? null
            : context.Issues.Include(i => i.Series).Include(i => i.MetadataProposals).First(i => i.Id == id);
    }

    public static Issue ResolveOrCreatePlaceholder(
        PaperbunkrDbContext context, string seriesName, string number, string? volume = null, int? year = null, string? format = null) =>
        ResolveOrCreatePlaceholder(context, seriesName, number, volume, year, format, out _);

    public static Issue ResolveOrCreatePlaceholder(
        PaperbunkrDbContext context, string seriesName, string number, string? volume, int? year, string? format, out bool wasCreated)
    {
        var existing = FindExisting(context, seriesName, number, volume, year, format);
        if (existing is not null)
        {
            wasCreated = false;
            return existing;
        }

        var resolution = ReadingListResolver.Resolve(context, [new ComicReference(seriesName, number, volume, year, format)]);
        var placeholder = ReadingListResolver.Materialize(context, resolution)[0].Issue;
        context.SaveChanges();
        wasCreated = true;
        return placeholder;
    }
}
