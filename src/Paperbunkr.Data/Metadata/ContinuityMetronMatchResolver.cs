using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

internal static class ContinuityMetronMatchResolver
{
    public static void SyncFromIssueDetails(PaperbunkrDbContext context, int seriesId, ComicProvider provider, IReadOnlyList<ComicVineIdName> universes)
    {
        if (provider != ComicProvider.Metron || universes.Count == 0)
        {
            return;
        }

        foreach (var universe in universes.Where(u => !string.IsNullOrWhiteSpace(u.Name)))
        {
            if (universe.ExternalId is not int externalId || externalId <= 0) continue;

            string metronId = externalId.ToString(CultureInfo.InvariantCulture);
            int? linkedId = ContinuityProviderIdentity.FindContinuityId(context, ComicProvider.Metron, metronId);
            Continuity continuity;
            if (linkedId is int exactId)
            {
                continuity = context.Continuities.First(c => c.Id == exactId);
            }
            else
            {
                bool hasExistingClaim = context.Continuities.Any(c => c.MetronId == metronId)
                    || context.ComicMetadataExternalIds.Any(e => e.EntityKind == ComicMetadataEntityKind.Continuity
                        && e.Provider == ComicProvider.Metron && e.ExternalId == metronId);
                if (hasExistingClaim) continue;

                continuity = new Continuity
                {
                    Name = universe.Name.Trim(),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                context.Continuities.Add(continuity);
                context.SaveChanges();
                if (!ContinuityProviderIdentity.TryAttach(context, continuity, ComicProvider.Metron, metronId))
                    continue;
            }

            if (ContinuityProviderIdentity.TryAttach(context, continuity, ComicProvider.Metron, metronId))
                ContinuityResolver.AddSeriesToContinuity(context, seriesId, continuity.Id);
        }
    }

    public static async Task<bool> RefreshUniverseDetailsAsync(PaperbunkrDbContext context, IMetronUniverses universes, int metronUniverseId, CancellationToken cancellationToken)
    {
        string externalId = metronUniverseId.ToString(CultureInfo.InvariantCulture);
        var continuity = context.Continuities.FirstOrDefault(item => item.MetronId == externalId);
        if (continuity is null)
        {
            return false;
        }

        MetronUniverseInfo? info = await universes.GetUniverseAsync(metronUniverseId, cancellationToken).ConfigureAwait(false);
        if (info is null)
        {
            return false;
        }

        string designation = info.Designation ?? string.Empty;
        string publisher = info.Publisher ?? string.Empty;
        string description = info.Description ?? string.Empty;
        if (continuity.Name == info.Name && continuity.Designation == designation
            && continuity.Publisher == publisher && continuity.Description == description)
        {
            return false;
        }

        continuity.Name = info.Name;
        continuity.Designation = designation;
        continuity.Publisher = publisher;
        continuity.Description = description;
        continuity.UpdatedAt = DateTime.UtcNow;
        context.SaveChanges();
        return true;
    }
}
