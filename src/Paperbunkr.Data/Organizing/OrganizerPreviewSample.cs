using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Organizing;

public static class OrganizerPreviewSample
{
    public static List<Issue> Pick(PaperbunkrDbContext context, int count = 6, int candidatePool = 400) =>
        context.Issues.AsNoTracking()
            .Include(i => i.Series)
            .Where(i => i.FilePath != null && !i.IsPlaceholder)
            .OrderBy(i => i.Id)
            .Take(candidatePool)
            .AsEnumerable()
            .GroupBy(i => i.SeriesId)
            .Select(g => g.First())
            .Take(count)
            .ToList();
}
