using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class EntityProfileFactResolver
{
    private static readonly ComicProvider[] MetronFirst =
        [ComicProvider.Metron, ComicProvider.ComicVine, ComicProvider.VerseDB];

    private static readonly ComicProvider[] ComicVineFirst =
        [ComicProvider.ComicVine, ComicProvider.Metron, ComicProvider.VerseDB];

    private static readonly ComicProvider[] ComicVineThenVerseDb =
        [ComicProvider.ComicVine, ComicProvider.VerseDB];

    private static readonly ComicProvider[] VerseDbFirst =
        [ComicProvider.VerseDB];

    public static IReadOnlyList<EntityFact> Resolve(
        ComicMetadataEntityKind entityKind,
        IReadOnlyList<EntityFact> facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        var result = new List<EntityFact>();
        foreach (var field in facts
                     .Where(fact => fact.Kind == entityKind)
                     .GroupBy(fact => fact.FactKind)
                     .OrderBy(group => group.Key))
        {
            var sourceSets = field
                .GroupBy(fact => (fact.SourceKind, fact.SourceProvider))
                .Select(group => new SourceSet(
                    group.Key.SourceKind,
                    group.Key.SourceProvider,
                    OrderRows(group)))
                .ToList();

            SourceSet? selected = SelectSourceSet(entityKind, field.Key, sourceSets);
            if (selected is null)
                continue;

            var seen = new HashSet<FactValue>();
            foreach (var fact in selected.Facts)
            {
                if (seen.Add(FactValue.From(fact)))
                    result.Add(fact);
            }
        }

        return result;
    }

    public static IReadOnlyList<EntityFact> ResolveForEntityPage(
        ComicMetadataEntityKind entityKind,
        IReadOnlyList<EntityFact> facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        if (entityKind != ComicMetadataEntityKind.Character)
            return Resolve(entityKind, facts);

        var result = new List<EntityFact>();
        foreach (var field in facts
                     .Where(fact => fact.Kind == entityKind)
                     .GroupBy(fact => fact.FactKind)
                     .OrderBy(group => group.Key))
        {
            var sourceSets = field
                .GroupBy(fact => (fact.SourceKind, fact.SourceProvider))
                .Select(group => new SourceSet(group.Key.SourceKind, group.Key.SourceProvider, OrderRows(group)))
                .ToList();

            if (IsProviderSpecificCharacterField(field.Key)
                && !sourceSets.Any(set => set.SourceKind == EntityFactSourceKind.User || set.Facts.Any(fact => fact.IsUserEdited)))
            {
                var preserved = new List<EntityFact>();
                foreach (var sourceSet in sourceSets
                    .Where(set => set.SourceKind == EntityFactSourceKind.Provider
                        && set.SourceProvider is ComicProvider.ComicVine or ComicProvider.VerseDB)
                    .OrderBy(set => set.SourceProvider == ComicProvider.ComicVine ? 0 : 1))
                {
                    var seenProviderValues = new HashSet<FactValue>();
                    preserved.AddRange(sourceSet.Facts.Where(fact => seenProviderValues.Add(FactValue.From(fact))));
                }

                if (preserved.Count > 0)
                {
                    result.AddRange(preserved);
                    continue;
                }
            }

            SourceSet? selected = SelectSourceSet(entityKind, field.Key, sourceSets);
            if (selected is null)
                continue;

            var seen = new HashSet<FactValue>();
            foreach (var fact in selected.Facts)
            {
                if (seen.Add(FactValue.From(fact)))
                    result.Add(fact);
            }
        }

        return result;
    }

    private static bool IsProviderSpecificCharacterField(EntityFactKind factKind) => factKind is
        EntityFactKind.RealName or EntityFactKind.Origin or EntityFactKind.Power or EntityFactKind.Debut;

    private static SourceSet? SelectSourceSet(
        ComicMetadataEntityKind entityKind,
        EntityFactKind factKind,
        IReadOnlyList<SourceSet> sourceSets)
    {
        SourceSet? userSet = sourceSets
            .Where(set => set.SourceKind == EntityFactSourceKind.User)
            .OrderBy(set => set.SourceProvider)
            .FirstOrDefault();
        if (userSet is not null)
            return userSet;

        SourceSet? explicitlyEditedSet = sourceSets
            .Where(set => set.Facts.Any(fact => fact.IsUserEdited))
            .OrderBy(set => ProviderPriorityIndex(entityKind, factKind, set.SourceProvider))
            .ThenBy(set => set.SourceKind)
            .ThenBy(set => set.SourceProvider)
            .FirstOrDefault();
        if (explicitlyEditedSet is not null)
            return explicitlyEditedSet;

        foreach (ComicProvider provider in ProviderPriority(entityKind, factKind))
        {
            SourceSet? preferred = sourceSets.FirstOrDefault(set =>
                set.SourceKind == EntityFactSourceKind.Provider && set.SourceProvider == provider);
            if (preferred is not null)
                return preferred;
        }

        SourceSet? legacySet = sourceSets
            .Where(set => set.SourceKind == EntityFactSourceKind.ExistingLegacy)
            .OrderBy(set => set.SourceProvider)
            .FirstOrDefault();
        if (legacySet is not null)
            return legacySet;

        return null;
    }

    private static IReadOnlyList<ComicProvider> ProviderPriority(
        ComicMetadataEntityKind entityKind,
        EntityFactKind factKind)
    {
        if (factKind is EntityFactKind.Description or EntityFactKind.Alias)
            return MetronFirst;

        if (entityKind == ComicMetadataEntityKind.Character
            && factKind is EntityFactKind.RealName or EntityFactKind.Origin
                or EntityFactKind.Power or EntityFactKind.Debut)
            return ComicVineThenVerseDb;

        if (entityKind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team
            && factKind is EntityFactKind.Creator or EntityFactKind.Team or EntityFactKind.Member)
            return MetronFirst;

        if (factKind is EntityFactKind.Born or EntityFactKind.Ally or EntityFactKind.Enemy)
            return factKind is EntityFactKind.Ally or EntityFactKind.Enemy
                ? ComicVineFirst
                : MetronFirst;

        if (IsVerseDbFirstField(factKind))
            return VerseDbFirst;

        return MetronFirst;
    }

    private static bool IsVerseDbFirstField(EntityFactKind factKind) => factKind is
        EntityFactKind.Ability or EntityFactKind.Weakness or EntityFactKind.Equipment
        or EntityFactKind.Gender or EntityFactKind.Birthday or EntityFactKind.Race
        or EntityFactKind.Birthplace or EntityFactKind.Occupation or EntityFactKind.Height
        or EntityFactKind.Weight or EntityFactKind.Citizenship or EntityFactKind.Education
        or EntityFactKind.EyeColor or EntityFactKind.HairColor or EntityFactKind.Role
        or EntityFactKind.LocalizedName or EntityFactKind.OriginalLanguage
        or EntityFactKind.AlterEgo or EntityFactKind.IsRealPerson or EntityFactKind.RightsStatus
        or EntityFactKind.AppearanceCount or EntityFactKind.SeriesCount or EntityFactKind.TeamCount
        or EntityFactKind.StoryArcCount or EntityFactKind.FormationDate or EntityFactKind.DisbandedDate
        or EntityFactKind.Headquarters or EntityFactKind.MemberCount or EntityFactKind.PublicListCount
        or EntityFactKind.BirthDate or EntityFactKind.DeathDate or EntityFactKind.Country
        or EntityFactKind.Award or EntityFactKind.FoundedYear or EntityFactKind.FirstPublishedYear
        or EntityFactKind.ParentCompany or EntityFactKind.Website or EntityFactKind.Status
        or EntityFactKind.Publisher or EntityFactKind.CreditCount or EntityFactKind.CharacterCount;

    private static int ProviderPriorityIndex(
        ComicMetadataEntityKind entityKind,
        EntityFactKind factKind,
        ComicProvider? provider)
    {
        if (provider is null)
            return int.MaxValue;

        IReadOnlyList<ComicProvider> priority = ProviderPriority(entityKind, factKind);
        for (int index = 0; index < priority.Count; index++)
        {
            if (priority[index] == provider.Value)
                return index;
        }

        return int.MaxValue;
    }

    private static IReadOnlyList<EntityFact> OrderRows(IEnumerable<EntityFact> facts) => facts
        .OrderBy(fact => fact.Position)
        .ThenBy(fact => fact.Value.Trim(), StringComparer.OrdinalIgnoreCase)
        .ThenBy(fact => fact.Value, StringComparer.Ordinal)
        .ThenBy(fact => fact.Detail, StringComparer.Ordinal)
        .ThenBy(fact => fact.Count)
        .ThenBy(fact => fact.LanguageCode, StringComparer.Ordinal)
        .ThenBy(fact => fact.IsOriginalLanguage)
        .ThenBy(fact => fact.Id)
        .ToList();

    private sealed record SourceSet(
        EntityFactSourceKind SourceKind,
        ComicProvider? SourceProvider,
        IReadOnlyList<EntityFact> Facts);

    private readonly record struct FactValue(
        string Value,
        string? Detail,
        int? Count,
        string? LanguageCode,
        bool IsOriginalLanguage)
    {
        public static FactValue From(EntityFact fact) => new(
            fact.Value.Trim().ToUpperInvariant(),
            fact.Detail?.Trim().ToUpperInvariant(),
            fact.Count,
            fact.LanguageCode?.Trim().ToUpperInvariant(),
            fact.IsOriginalLanguage);
    }
}
