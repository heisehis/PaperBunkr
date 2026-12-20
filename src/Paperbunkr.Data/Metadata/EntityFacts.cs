using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class EntityFactStore
{
    public static IReadOnlyList<EntityFact> Load(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id) =>
        context.EntityFacts.AsNoTracking().Where(f => f.Kind == kind && f.EntityId == id)
            .OrderBy(f => f.FactKind).ThenBy(f => f.SourceKind).ThenBy(f => f.SourceProvider).ThenBy(f => f.Position).ToList();

    public static bool Save(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, IReadOnlyList<ProfileFact> facts)
    {
        return ReplaceFacts(context, kind, id, EntityFactSourceKind.ExistingLegacy, null, facts);
    }

    public static bool ReplaceProviderFacts(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id,
        ComicProvider provider, IReadOnlyList<ProfileFact> facts) =>
        ReplaceFacts(context, kind, id, EntityFactSourceKind.Provider, provider, facts);

    public static bool ReplaceUserFacts(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id,
        IReadOnlyList<ProfileFact> facts) =>
        ReplaceFacts(context, kind, id, EntityFactSourceKind.User, null, facts);

    public static bool ApplyReviewedVerseDbFacts(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id,
        IReadOnlyList<ProfileFact> acceptedFacts)
    {
        return ReplaceFacts(context, kind, id, EntityFactSourceKind.Provider, ComicProvider.VerseDB, acceptedFacts, userSelected: true);
    }

    public static void SetRealName(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, string? realName)
    {
        if (string.IsNullOrWhiteSpace(realName))
        {
            var userFacts = context.EntityFacts.Where(fact => fact.Kind == kind && fact.EntityId == id
                && fact.FactKind == EntityFactKind.RealName
                && (fact.SourceKind == EntityFactSourceKind.User
                    || (fact.SourceKind == EntityFactSourceKind.ExistingLegacy && fact.IsUserEdited))).ToList();
            userFacts.AddRange(context.EntityFacts.Local.Where(fact => fact.Kind == kind && fact.EntityId == id
                && fact.FactKind == EntityFactKind.RealName
                && (fact.SourceKind == EntityFactSourceKind.User
                    || (fact.SourceKind == EntityFactSourceKind.ExistingLegacy && fact.IsUserEdited))
                && !userFacts.Contains(fact)).ToList());
            context.EntityFacts.RemoveRange(userFacts);
            return;
        }

        ReplaceUserFacts(context, kind, id, new[] { new ProfileFact(EntityFactKind.RealName, realName.Trim()) });
    }

    private static bool ReplaceFacts(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id,
        EntityFactSourceKind sourceKind, ComicProvider? provider, IReadOnlyList<ProfileFact> facts, bool userSelected = false)
    {
        if (sourceKind == EntityFactSourceKind.Provider && provider is null)
            throw new ArgumentException("Provider facts require a provider.", nameof(provider));

        var rows = facts.Where(fact => !string.IsNullOrWhiteSpace(fact.Value))
            .Select(fact => fact with
            {
                Value = fact.Value.Trim(),
                Detail = string.IsNullOrWhiteSpace(fact.Detail) ? null : fact.Detail.Trim(),
                LanguageCode = string.IsNullOrWhiteSpace(fact.LanguageCode) ? null : fact.LanguageCode.Trim(),
            })
            .GroupBy(fact => new
            {
                fact.Kind,
                Value = fact.Value.ToUpperInvariant(),
                Detail = fact.Detail?.ToUpperInvariant(),
                fact.Count,
                LanguageCode = fact.LanguageCode?.ToUpperInvariant(),
                fact.IsOriginalLanguage,
            })
            .Select(group => group.First())
            .ToList();
        if (rows.Count == 0) return false;

        var factKinds = rows.Select(fact => fact.Kind).Distinct().ToList();
        if (sourceKind != EntityFactSourceKind.User)
        {
            var state = context.EntityPageStates.AsNoTracking().FirstOrDefault(s => s.Kind == kind && s.EntityId == id);
            factKinds = factKinds.Where(factKind => !IsLocked(context, kind, id, factKind, state)).ToList();
        }
        if (factKinds.Count == 0) return false;

        bool IsOwnedBySource(EntityFact fact) => fact.Kind == kind && fact.EntityId == id
            && factKinds.Contains(fact.FactKind) && fact.SourceKind == sourceKind
            && (sourceKind == EntityFactSourceKind.Provider
                ? fact.SourceProvider == provider
                : fact.SourceProvider is null);
        var previous = context.EntityFacts.Where(fact => fact.Kind == kind && fact.EntityId == id
            && factKinds.Contains(fact.FactKind) && fact.SourceKind == sourceKind
            && (sourceKind == EntityFactSourceKind.Provider
                ? fact.SourceProvider == provider
                : fact.SourceProvider == null)).ToList();
        previous.AddRange(context.EntityFacts.Local.Where(fact => IsOwnedBySource(fact) && !previous.Contains(fact)).ToList());
        context.EntityFacts.RemoveRange(previous);

        foreach (var factKind in factKinds)
        {
            var kindRows = rows.Where(fact => fact.Kind == factKind).ToList();
            for (int position = 0; position < kindRows.Count; position++)
            {
                var fact = kindRows[position];
                context.EntityFacts.Add(new EntityFact
                {
                    Kind = kind,
                    EntityId = id,
                    FactKind = factKind,
                    Position = position,
                    Value = fact.Value,
                    Detail = fact.Detail,
                    Count = fact.Count,
                    LanguageCode = fact.LanguageCode,
                    IsOriginalLanguage = fact.IsOriginalLanguage,
                    SourceKind = sourceKind,
                    SourceProvider = sourceKind == EntityFactSourceKind.Provider ? provider : null,
                    IsUserEdited = sourceKind == EntityFactSourceKind.User || userSelected,
                });
            }
        }

        return true;
    }

    private static bool IsLocked(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id,
        EntityFactKind factKind, EntityPageState? state)
    {
        bool edited = factKind switch
        {
            EntityFactKind.RealName => state?.Edited.HasFlag(EntityEditedFields.RealName) == true,
            EntityFactKind.Description => state?.Edited.HasFlag(EntityEditedFields.Description) == true,
            EntityFactKind.Alias => state?.Edited.HasFlag(EntityEditedFields.Aliases) == true,
            _ => false,
        };
        if (edited) return true;

        if (context.EntityFacts.Local.Any(existing => existing.Kind == kind && existing.EntityId == id
            && existing.FactKind == factKind && (existing.IsUserEdited || existing.SourceKind == EntityFactSourceKind.User)
            && context.Entry(existing).State != EntityState.Deleted))
            return true;

        return context.EntityFacts.Any(existing => existing.Kind == kind && existing.EntityId == id
            && existing.FactKind == factKind && (existing.IsUserEdited || existing.SourceKind == EntityFactSourceKind.User));
    }

    public static IReadOnlyList<string> CreatedBy(PaperbunkrDbContext context, string creatorName, int take) =>
        context.EntityFacts.AsNoTracking()
            .Where(f => f.Kind == ComicMetadataEntityKind.Character && f.FactKind == EntityFactKind.Creator)
            .Select(f => new { f.EntityId, f.Value }).AsEnumerable()
            .Where(f => string.Equals(f.Value, creatorName, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.EntityId).Distinct().Take(take).ToList()
            .Select(id => context.Characters.Where(c => c.Id == id).Select(c => c.Name).FirstOrDefault())
            .OfType<string>().ToList();
}
