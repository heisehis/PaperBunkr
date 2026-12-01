using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine;

namespace Paperbunkr.Data.Metadata;

public static class ContinuityUniverseSweep
{
    public const int DefaultBatchSize = 20;

    public static async Task<int> RunAsync(Func<PaperbunkrDbContext> contextFactory, IMetronUniverses universes, int batchSize, CancellationToken cancellationToken)
    {
        System.Collections.Generic.List<(int Id, int MetronId)> due;
        using (var context = contextFactory())
        {
            due = context.Continuities.Where(c => c.MetronId != null
                    && (c.Designation == null || c.Publisher == null || c.Description == null))
                .OrderBy(c => c.Id)
                .Select(c => new { c.Id, c.MetronId })
                .AsEnumerable()
                .Where(c => int.TryParse(c.MetronId, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))
                .Select(c => (c.Id, int.Parse(c.MetronId!, System.Globalization.CultureInfo.InvariantCulture)))
                .Take(Math.Max(1, batchSize))
                .ToList();
        }

        int updated = 0;
        foreach (var (id, metronId) in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            MetronUniverseInfo? info;
            try
            {
                info = await universes.GetUniverseAsync(metronId, cancellationToken).ConfigureAwait(false);
            }
            catch (ComicVineException)
            {
                break;
            }

            using var write = contextFactory();
            var continuity = write.Continuities.FirstOrDefault(c => c.Id == id);
            if (continuity is null || (continuity.Designation is not null && continuity.Publisher is not null && continuity.Description is not null))
            {
                continue;
            }

            if (info is null)
            {
                continuity.Designation ??= string.Empty;
                continuity.Publisher ??= string.Empty;
                continuity.Description ??= string.Empty;
                write.SaveChanges();
                continue;
            }

            bool changed = continuity.Name != info.Name
                || continuity.Designation != (info.Designation ?? string.Empty)
                || continuity.Publisher != (info.Publisher ?? string.Empty)
                || continuity.Description != (info.Description ?? string.Empty);
            continuity.Name = info.Name;
            continuity.Designation = info.Designation ?? string.Empty;
            continuity.Publisher = info.Publisher ?? string.Empty;
            continuity.Description = info.Description ?? string.Empty;
            if (changed) updated++;
            write.SaveChanges();
        }

        return updated;
    }
}
