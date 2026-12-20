using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.EntityPages;

public sealed class EntityProfileFactResolverTests
{
    private static EntityFact Fact(
        EntityFactKind field,
        string value,
        ComicMetadataEntityKind entityKind = ComicMetadataEntityKind.Character,
        ComicProvider? provider = null,
        EntityFactSourceKind sourceKind = EntityFactSourceKind.Provider,
        int position = 0,
        bool isUserEdited = false,
        string? detail = null,
        string? languageCode = null,
        bool isOriginalLanguage = false) => new()
    {
        Kind = entityKind,
        EntityId = 1,
        FactKind = field,
        Value = value,
        Position = position,
        SourceKind = sourceKind,
        SourceProvider = provider,
        IsUserEdited = isUserEdited,
        Detail = detail,
        LanguageCode = languageCode,
        IsOriginalLanguage = isOriginalLanguage,
    };

    [Fact]
    public void CharacterPower_UsesComicVinesOrderedSetAndRemovesTrimmedCaseInsensitiveDuplicates()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Power, "Flight", provider: ComicProvider.ComicVine, position: 1),
            Fact(EntityFactKind.Power, "Weather control", provider: ComicProvider.ComicVine, position: 0),
            Fact(EntityFactKind.Power, " weather CONTROL ", provider: ComicProvider.ComicVine, position: 2),
            Fact(EntityFactKind.Power, "Energy projection", provider: ComicProvider.VerseDB),
            Fact(EntityFactKind.Power, "Gadgets", provider: ComicProvider.Metron),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Collection(resolved,
            fact => Assert.Equal("Weather control", fact.Value),
            fact => Assert.Equal("Flight", fact.Value));
        Assert.All(resolved, fact => Assert.Equal(ComicProvider.ComicVine, fact.SourceProvider));
    }

    [Fact]
    public void CharacterRelationships_UseMetronFullSetWithoutMergingOtherProviders()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Team, "X-Force", provider: ComicProvider.VerseDB, position: 0),
            Fact(EntityFactKind.Team, "X-Men", provider: ComicProvider.Metron, position: 1),
            Fact(EntityFactKind.Team, "Young Avengers", provider: ComicProvider.ComicVine, position: 0),
            Fact(EntityFactKind.Team, "Fantastic Four", provider: ComicProvider.Metron, position: 0),
            Fact(EntityFactKind.Creator, "Alex Rivera", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Creator, "R. North", provider: ComicProvider.Metron),
            Fact(EntityFactKind.Creator, "S. Vale", provider: ComicProvider.Metron, position: 1),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "R. North", "S. Vale", "Fantastic Four", "X-Men" },
            resolved.Select(fact => fact.Value));
        Assert.All(resolved, fact => Assert.Equal(ComicProvider.Metron, fact.SourceProvider));
    }

    [Fact]
    public void DescriptionAndAliases_PreferMetronAndKeepOnlyItsAliasSet()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Description, "ComicVine biography", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Description, "Metron biography", provider: ComicProvider.Metron),
            Fact(EntityFactKind.Alias, "Night Courier", provider: ComicProvider.Metron, position: 1),
            Fact(EntityFactKind.Alias, "Dispatch Nine", provider: ComicProvider.Metron, position: 0),
            Fact(EntityFactKind.Alias, " dispatch nine ", provider: ComicProvider.Metron, position: 2),
            Fact(EntityFactKind.Alias, "The Late Shift", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Alias, "Nocturne", provider: ComicProvider.VerseDB),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "Dispatch Nine", "Night Courier", "Metron biography" },
            resolved.Select(fact => fact.Value));
        Assert.All(resolved, fact => Assert.Equal(ComicProvider.Metron, fact.SourceProvider));
    }

    [Fact]
    public void SameLocalizedNameInDifferentLanguages_IsNotCollapsedAsADuplicate()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.LocalizedName, "Batman", provider: ComicProvider.VerseDB, languageCode: "en"),
            Fact(EntityFactKind.LocalizedName, "Batman", provider: ComicProvider.VerseDB, languageCode: "fr"),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "en", "fr" }, resolved.Select(fact => fact.LanguageCode));
    }

    [Fact]
    public void VerseDbOnlyField_PrefersVerseDbAndEstablishedFieldFallsBackToVerseDb()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Citizenship, "Other citizenship", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Citizenship, "Canadian", provider: ComicProvider.VerseDB),
            Fact(EntityFactKind.Power, "Energy projection", provider: ComicProvider.VerseDB),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "Energy projection", "Canadian" }, resolved.Select(fact => fact.Value));
        Assert.All(resolved, fact => Assert.Equal(ComicProvider.VerseDB, fact.SourceProvider));
    }

    [Fact]
    public void CharacterSheet_UsesTheMockFieldSplitAcrossSourcesWithoutMergingSets()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Power, "Route sense", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Power, "Enhanced reflexes", provider: ComicProvider.VerseDB),
            Fact(EntityFactKind.Team, "Night Route", provider: ComicProvider.Metron),
            Fact(EntityFactKind.Team, "Avengers", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Height, "168 cm", provider: ComicProvider.VerseDB),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "Route sense", "Night Route", "168 cm" }, resolved.Select(fact => fact.Value));
        Assert.Equal(new ComicProvider?[] { ComicProvider.ComicVine, ComicProvider.Metron, ComicProvider.VerseDB },
            resolved.Select(fact => fact.SourceProvider));
    }

    [Fact]
    public void EntityPage_PreservesComicVineAndVerseDbCharacterFactSetsSeparately()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Power, "Route sense", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Power, "Night sight", provider: ComicProvider.ComicVine, position: 1),
            Fact(EntityFactKind.Power, "Flight", provider: ComicProvider.VerseDB),
            Fact(EntityFactKind.Origin, "Human", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Origin, "Enhanced human", provider: ComicProvider.VerseDB),
        };

        var resolved = EntityProfileFactResolver.ResolveForEntityPage(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "Route sense", "Night sight", "Enhanced human", "Human", "Flight" }
                .OrderBy(value => value, StringComparer.Ordinal),
            resolved.Select(fact => fact.Value).OrderBy(value => value, StringComparer.Ordinal));
        Assert.Equal(ComicProvider.ComicVine, Assert.Single(resolved.Where(fact => fact.FactKind == EntityFactKind.Power && fact.Value == "Route sense")).SourceProvider);
        Assert.Equal(ComicProvider.VerseDB, Assert.Single(resolved.Where(fact => fact.FactKind == EntityFactKind.Power && fact.Value == "Flight")).SourceProvider);
        Assert.Equal(ComicProvider.ComicVine, Assert.Single(resolved.Where(fact => fact.FactKind == EntityFactKind.Origin && fact.Value == "Human")).SourceProvider);
        Assert.Equal(ComicProvider.VerseDB, Assert.Single(resolved.Where(fact => fact.FactKind == EntityFactKind.Origin && fact.Value == "Enhanced human")).SourceProvider);
    }

    [Fact]
    public void EntityPage_ManualCharacterFactKeepsTheExistingResolverPrecedence()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Power, "ComicVine power", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Power, "Reviewed VerseDB power", provider: ComicProvider.VerseDB, isUserEdited: true),
        };

        var resolved = EntityProfileFactResolver.ResolveForEntityPage(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "Reviewed VerseDB power" }, resolved.Select(fact => fact.Value));
    }

    [Fact]
    public void UserRowsAndExplicitlyEditedProviderSet_OverrideDefaultPriority()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.RealName, "CV real name", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.RealName, "User real name", sourceKind: EntityFactSourceKind.User),
            Fact(EntityFactKind.Power, "CV power", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Power, "Reviewed power A", provider: ComicProvider.VerseDB, position: 0, isUserEdited: true),
            Fact(EntityFactKind.Power, "Reviewed power B", provider: ComicProvider.VerseDB, position: 1),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Equal(new[] { "User real name", "Reviewed power A", "Reviewed power B" },
            resolved.Select(fact => fact.Value));
        Assert.Equal(EntityFactSourceKind.User, resolved[0].SourceKind);
        Assert.All(resolved.Skip(1), fact => Assert.Equal(ComicProvider.VerseDB, fact.SourceProvider));
    }

    [Fact]
    public void OutputOrdering_IsStableForShuffledRowsAndEqualPositions()
    {
        var first = new[]
        {
            Fact(EntityFactKind.Description, "Description", provider: ComicProvider.Metron),
            Fact(EntityFactKind.Power, "Zulu", provider: ComicProvider.ComicVine),
            Fact(EntityFactKind.Power, "Alpha", provider: ComicProvider.ComicVine),
        };
        var second = first.Reverse().ToArray();

        var firstResult = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, first);
        var secondResult = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, second);

        Assert.Equal(firstResult.Select(fact => (fact.FactKind, fact.Value)),
            secondResult.Select(fact => (fact.FactKind, fact.Value)));
        Assert.Equal(new[] { "Alpha", "Zulu", "Description" }, firstResult.Select(fact => fact.Value));
    }

    [Fact]
    public void Resolver_FiltersRowsFromOtherEntityKinds()
    {
        var facts = new[]
        {
            Fact(EntityFactKind.Team, "X-Men", provider: ComicProvider.Metron),
            Fact(EntityFactKind.Team, "Justice League", entityKind: ComicMetadataEntityKind.Team, provider: ComicProvider.Metron),
        };

        var resolved = EntityProfileFactResolver.Resolve(ComicMetadataEntityKind.Character, facts);

        Assert.Single(resolved);
        Assert.Equal("X-Men", resolved[0].Value);
    }
}
