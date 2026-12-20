using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ContinuityProviderIdentity
{
    public static string? GetExternalId(PaperbunkrDbContext context, int continuityId, ComicProvider provider)
    {
        string? linked = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Continuity
                && e.EntityId == continuityId && e.Provider == provider)
            .Select(e => e.ExternalId)
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(linked)) return linked;

        return provider == ComicProvider.Metron
            ? context.Continuities.AsNoTracking().Where(c => c.Id == continuityId).Select(c => c.MetronId).FirstOrDefault()
            : null;
    }

    public static int? FindContinuityId(PaperbunkrDbContext context, ComicProvider provider, string externalId)
    {
        string? normalized = Normalize(externalId);
        if (normalized is null) return null;

        var ids = context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Continuity
                && e.Provider == provider && e.ExternalId == normalized)
            .Select(e => (int?)e.EntityId)
            .ToList();

        if (provider == ComicProvider.Metron)
        {
            ids.AddRange(context.Continuities.AsNoTracking()
                .Where(c => c.MetronId == normalized)
                .Select(c => (int?)c.Id)
                .ToList());
        }

        var distinctIds = ids.Where(id => id is not null).Select(id => id!.Value).Distinct().Take(2).ToList();
        return distinctIds.Count == 1 ? distinctIds[0] : null;
    }

    public static bool TryAttach(PaperbunkrDbContext context, Continuity continuity, ComicProvider provider, string externalId)
    {
        string? normalized = Normalize(externalId);
        if (normalized is null || provider is not (ComicProvider.Metron or ComicProvider.VerseDB)) return false;

        var existing = context.ComicMetadataExternalIds.FirstOrDefault(e =>
            e.EntityKind == ComicMetadataEntityKind.Continuity
            && e.EntityId == continuity.Id
            && e.Provider == provider);
        if (existing is not null && !string.Equals(existing.ExternalId, normalized, StringComparison.Ordinal)) return false;

        bool ownedElsewhere = context.ComicMetadataExternalIds.Any(e =>
            e.EntityKind == ComicMetadataEntityKind.Continuity
            && e.Provider == provider
            && e.ExternalId == normalized
            && e.EntityId != continuity.Id);
        if (ownedElsewhere) return false;

        if (provider == ComicProvider.Metron)
        {
            bool legacyOwnedElsewhere = context.Continuities.Any(c => c.Id != continuity.Id && c.MetronId == normalized);
            if (legacyOwnedElsewhere) return false;
            if (!string.IsNullOrWhiteSpace(continuity.MetronId) && continuity.MetronId != normalized) return false;
        }

        if (existing is null)
        {
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Continuity,
                EntityId = continuity.Id,
                Provider = provider,
                ExternalId = normalized,
            });
        }

        if (provider == ComicProvider.Metron) continuity.MetronId ??= normalized;
        context.SaveChanges();
        return true;
    }

    public static string? Normalize(string? externalId)
    {
        if (!int.TryParse(externalId, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0)
            return null;
        return id.ToString(CultureInfo.InvariantCulture);
    }
}
