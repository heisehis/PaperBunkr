using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ContinuitySuggestion(Series Series, string? WikidataQid, string? FandomKey, string UniverseLabel, string? UniverseDescription, FormatSignalStrength Strength, string Reason,
    int? MetronUniverseId = null, string? MetronDesignation = null, string? MetronPublisher = null);

internal static class ContinuityWikidataMatchResolver
{
    private const string ComicsCharacterQid = "Q1114461";

    private const string ElseworldsImprintQid = "Q194712";

    private const string AlternateHistoryComicsGenreQid = "Q16657177";

    private static readonly string[] NonCanonMarkers = { "Elseworlds", "Elseworld", "What If", "Imaginary Story", "Imaginary Tale", "Amalgam" };

    private const string FictionalUniverseQid = "Q559618";

    private const string DcMultiverseWorldQid = "Q92343145";

    private sealed record LocationWhitelistEntry(string? Qid, string? FandomKey, string Label, string? Description = null);

    private static readonly IReadOnlyDictionary<string, LocationWhitelistEntry> LocationUniverseWhitelist = new Dictionary<string, LocationWhitelistEntry>(StringComparer.OrdinalIgnoreCase)
    {
        ["Earth-616"] = new(Qid: "Q2246088", FandomKey: null, Label: "Earth-616"),
        ["Earth-1610"] = new(Qid: "Q116671834", FandomKey: null, Label: "Earth-1610"),
        ["Earth-295"] = new(Qid: "Q111976149", FandomKey: null, Label: "Earth-295"),
        ["New Earth"] = new(Qid: "Q28195263", FandomKey: null, Label: "New Earth"),
        ["Prime Earth"] = new(Qid: "Q113001257", FandomKey: null, Label: "Prime Earth"),
        ["Earth-2"] = new(Qid: "Q1752718", FandomKey: null, Label: "Earth-Two"),
        ["Earth-Two"] = new(Qid: "Q1752718", FandomKey: null, Label: "Earth-Two"),
        ["Earth-3"] = new(Qid: "Q3984524", FandomKey: null, Label: "Earth-Three"),
        ["Earth-Three"] = new(Qid: "Q3984524", FandomKey: null, Label: "Earth-Three"),

        ["Earth-928"] = new(Qid: null, FandomKey: "Earth-928", Label: "Earth-928 (2099)", Description: "Marvel's futuristic 2099 timeline, home of Spider-Man 2099."),
        ["Earth-58163"] = new(Qid: null, FandomKey: "Earth-58163", Label: "Earth-58163 (House of M)", Description: "The reality created by Scarlet Witch's 2005 House of M event."),
        ["Earth-2149"] = new(Qid: null, FandomKey: "Earth-2149", Label: "Earth-2149 (Marvel Zombies)", Description: "The zombie-infected reality of the Marvel Zombies imprint."),
        ["Earth-Z"] = new(Qid: null, FandomKey: "Earth-2149", Label: "Earth-2149 (Marvel Zombies)", Description: "The zombie-infected reality of the Marvel Zombies imprint."),
        ["Earth-807128"] = new(Qid: null, FandomKey: "Earth-807128", Label: "Earth-807128 (Old Man Logan)", Description: "The devastated future reality of the Old Man Logan storyline."),
        ["Earth-90210"] = new(Qid: null, FandomKey: "Earth-807128", Label: "Earth-807128 (Old Man Logan)", Description: "The devastated future reality of the Old Man Logan storyline."),
        ["Earth-61112"] = new(Qid: null, FandomKey: "Earth-61112", Label: "Earth-61112 (Age of Ultron)", Description: "The reality reshaped by Ultron's conquest in the 2013 Age of Ultron event."),
        ["Earth-2301"] = new(Qid: null, FandomKey: "Earth-2301", Label: "Earth-2301 (Mangaverse)", Description: "Marvel's manga/anime-styled alternate reality."),
        ["Earth-65"] = new(Qid: null, FandomKey: "Earth-65", Label: "Earth-65 (Spider-Gwen)", Description: "Home reality of Ghost-Spider/Spider-Gwen."),
        ["Earth-14211"] = new(Qid: null, FandomKey: "Earth-65", Label: "Earth-65 (Spider-Gwen)", Description: "Home reality of Ghost-Spider/Spider-Gwen."),

        ["Earth-1"] = new(Qid: null, FandomKey: "Earth-1", Label: "Earth-1 (Earth One)", Description: "DC's standalone \"Earth One\" original-graphic-novel line, distinct from Prime Earth."),
        ["Earth-4"] = new(Qid: null, FandomKey: "Earth-4", Label: "Earth-4", Description: "Home of DC's Charlton-derived characters, the basis for Watchmen."),
        ["Earth-5"] = new(Qid: null, FandomKey: "Earth-5", Label: "Earth-5 (Marvel Family)", Description: "Home of the classic Shazam/Marvel Family cast."),
        ["Earth-8"] = new(Qid: null, FandomKey: "Earth-8", Label: "Earth-8 (Meta Militia)", Description: "Home of DC's explicit Marvel Comics analogue heroes."),
        ["Earth-10"] = new(Qid: null, FandomKey: "Earth-10", Label: "Earth-10 (Overman)", Description: "The reality where the Nazis won World War II."),
        ["Earth-11"] = new(Qid: null, FandomKey: "Earth-11", Label: "Earth-11", Description: "The reality where DC's major heroes are gender-flipped."),
        ["Earth-12"] = new(Qid: null, FandomKey: "Earth-12", Label: "Earth-12 (Batman Beyond)", Description: "The future reality of Batman Beyond."),
        ["Earth-19"] = new(Qid: null, FandomKey: "Earth-19", Label: "Earth-19 (Gaslight)", Description: "DC's Victorian-era reality, setting of Batman: Gotham by Gaslight."),
        ["Earth-1889"] = new(Qid: null, FandomKey: "Earth-19", Label: "Earth-19 (Gaslight)", Description: "DC's Victorian-era reality, setting of Batman: Gotham by Gaslight."),
        ["Earth-20"] = new(Qid: null, FandomKey: "Earth-20", Label: "Earth-20", Description: "DC's pulp-era reality."),
        ["Earth-21"] = new(Qid: null, FandomKey: "Earth-21", Label: "Earth-21 (New Frontier)", Description: "The reality of DC: The New Frontier."),
        ["Earth-22"] = new(Qid: null, FandomKey: "Earth-22", Label: "Earth-22 (Kingdom Come)", Description: "The near-future reality of Kingdom Come."),
        ["Earth-96"] = new(Qid: null, FandomKey: "Earth-22", Label: "Earth-22 (Kingdom Come)", Description: "The near-future reality of Kingdom Come."),
        ["Earth-23"] = new(Qid: null, FandomKey: "Earth-23", Label: "Earth-23 (President Superman)", Description: "Home of Calvin Ellis, the Superman who is also President."),
        ["Earth-30"] = new(Qid: null, FandomKey: "Earth-30", Label: "Earth-30 (Red Son)", Description: "The reality of Superman: Red Son."),
        ["Earth-1598"] = new(Qid: null, FandomKey: "Earth-30", Label: "Earth-30 (Red Son)", Description: "The reality of Superman: Red Son."),
    };

    private const int MaxCharactersPerSeries = 5;

    private static readonly TimeSpan NegativeCacheTtl = TimeSpan.FromDays(30);

    private const int MaxSeriesPerFullScan = 20;

    public static async Task<IReadOnlyList<ContinuitySuggestion>> GetSuggestionsAsync(
        PaperbunkrDbContext context,
        WikidataClient client,
        CancellationToken cancellationToken,
        int? onlySeriesId = null,
        IProgress<(int Done, int Total)>? progress = null,
        bool capToBoundedRun = true,
        Action<ContinuitySuggestion>? onSuggestionFound = null)
    {
        var alreadyInContinuity = context.ContinuityMemberships.Select(m => m.SeriesId).ToHashSet();

        var dismissed = context.ContinuitySuggestionDismissals
            .Select(d => new { d.SeriesId, d.WikidataQid })
            .AsEnumerable()
            .Select(d => (d.SeriesId, d.WikidataQid))
            .ToHashSet();

        var fandomDismissed = context.ContinuityFandomSuggestionDismissals
            .Select(d => new { d.SeriesId, d.FandomKey })
            .AsEnumerable()
            .Select(d => (d.SeriesId, d.FandomKey))
            .ToHashSet();

        DateTime cacheHorizon = DateTime.UtcNow - NegativeCacheTtl;
        var negativeCachedCharacterIds = context.ContinuityCharacterLookupNegativeCaches
            .Where(c => c.CheckedAt >= cacheHorizon)
            .Select(c => c.CharacterId)
            .ToHashSet();

        var eligibleSeries = context.Series
            .Where(s => !alreadyInContinuity.Contains(s.Id) && (onlySeriesId == null || s.Id == onlySeriesId))
            .ToList();

        var candidateSeries = onlySeriesId is not null || !capToBoundedRun
            ? eligibleSeries
            : eligibleSeries.OrderBy(_ => Guid.NewGuid()).Take(MaxSeriesPerFullScan).ToList();

        var universeLabelCache = new Dictionary<string, (string Label, string? Description)>();
        var suggestions = new List<ContinuitySuggestion>();
        int seriesIndex = 0;

        foreach (var series in candidateSeries)
        {
            progress?.Report((++seriesIndex, candidateSeries.Count));

            if (IsLocallyMarkedNonCanon(context, series))
            {
                continue;
            }

            var locationMatch = await TryResolveLocationUniverseAsync(context, client, series, cancellationToken).ConfigureAwait(false);
            if (locationMatch is not null)
            {
                var (locationText, qid, fandomKey, locationLabel, locationDescription) = locationMatch.Value;
                bool isDismissed = qid is not null
                    ? dismissed.Contains((series.Id, qid))
                    : fandomDismissed.Contains((series.Id, fandomKey!));

                if (!isDismissed)
                {
                    string? resolvedDescription = locationDescription;
                    if (qid is not null)
                    {
                        (_, resolvedDescription) = await ResolveUniverseDetailsAsync(client, qid, universeLabelCache, cancellationToken).ConfigureAwait(false);
                    }

                    string locationReason = $"Location tag \"{locationText}\" names \"{locationLabel}\" directly";
                    var locationSuggestion = new ContinuitySuggestion(series, qid, fandomKey, locationLabel, resolvedDescription, FormatSignalStrength.Strong, locationReason);
                    suggestions.Add(locationSuggestion);
                    onSuggestionFound?.Invoke(locationSuggestion);
                }

                continue;
            }

            var characters = CharacterResolver.GetTopCharactersForSeries(context, series.Id, MaxCharactersPerSeries);
            if (characters.Count == 0)
            {
                continue;
            }

            var votes = new Dictionary<string, int>();
            foreach (var character in characters)
            {
                if (negativeCachedCharacterIds.Contains(character.Id))
                {
                    continue;
                }

                string? universeQid = await ResolveCharacterUniverseAsync(context, client, character, cancellationToken).ConfigureAwait(false);
                if (universeQid is not null)
                {
                    votes[universeQid] = votes.GetValueOrDefault(universeQid) + 1;
                }
            }

            if (votes.Count == 0)
            {
                continue;
            }

            var top = votes.OrderByDescending(kv => kv.Value).First();
            if (dismissed.Contains((series.Id, top.Key)))
            {
                continue;
            }

            if (await IsWikidataFlaggedNonCanonAsync(client, series.Name, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            var (label, description) = await ResolveUniverseDetailsAsync(client, top.Key, universeLabelCache, cancellationToken).ConfigureAwait(false);
            var strength = top.Value >= 2 ? FormatSignalStrength.Strong : FormatSignalStrength.Weak;
            string reason = $"{top.Value} of {characters.Count} recurring characters (by appearance count) link to \"{label}\" on Wikidata";

            var characterSuggestion = new ContinuitySuggestion(series, top.Key, null, label, description, strength, reason);
            suggestions.Add(characterSuggestion);
            onSuggestionFound?.Invoke(characterSuggestion);
        }

        return suggestions;
    }

    private static bool IsLocallyMarkedNonCanon(PaperbunkrDbContext context, Series series)
    {
        if (ContainsNonCanonMarker(series.Name))
        {
            return true;
        }

        var issueFields = context.Issues
            .Where(i => i.SeriesId == series.Id)
            .Select(i => new { i.SeriesGroup, i.Format })
            .ToList();

        return issueFields.Any(f => ContainsNonCanonMarker(f.SeriesGroup) || ContainsNonCanonMarker(f.Format));
    }

    private static bool ContainsNonCanonMarker(string? text) =>
        !string.IsNullOrEmpty(text) && NonCanonMarkers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));

    private static readonly char[] LocationSeparators = { ',', ';' };

    private static IEnumerable<string> ParseLocations(string? locationsText) =>
        (locationsText ?? string.Empty)
            .Split(LocationSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static async Task<(string LocationText, string? Qid, string? FandomKey, string Label, string? Description)?> TryResolveLocationUniverseAsync(PaperbunkrDbContext context, WikidataClient client, Series series, CancellationToken cancellationToken)
    {
        var locations = context.Issues
            .Where(i => i.SeriesId == series.Id)
            .Select(i => i.Locations)
            .ToList()
            .SelectMany(ParseLocations)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (string location in locations)
        {
            if (LocationUniverseWhitelist.TryGetValue(location, out var known))
            {
                return (location, known.Qid, known.FandomKey, known.Label, known.Description);
            }
        }

        foreach (string location in locations)
        {
            var results = await client.SearchEntitiesAsync(location, cancellationToken).ConfigureAwait(false);
            foreach (var result in results.Take(3))
            {
                var entity = await client.GetEntityAsync(result.Qid, cancellationToken).ConfigureAwait(false);
                if (entity is not null && (entity.InstanceOfQids.Contains(FictionalUniverseQid) || entity.InstanceOfQids.Contains(DcMultiverseWorldQid)))
                {
                    return (location, entity.Qid, null, entity.Label, entity.Description);
                }
            }
        }

        return null;
    }

    private static async Task<bool> IsWikidataFlaggedNonCanonAsync(WikidataClient client, string seriesName, CancellationToken cancellationToken)
    {
        var results = await client.SearchEntitiesAsync(seriesName, cancellationToken).ConfigureAwait(false);
        foreach (var result in results.Take(3))
        {
            var entity = await client.GetEntityAsync(result.Qid, cancellationToken).ConfigureAwait(false);
            if (entity is not null && (entity.PublisherQids.Contains(ElseworldsImprintQid) || entity.GenreQids.Contains(AlternateHistoryComicsGenreQid)))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<string?> ResolveCharacterUniverseAsync(PaperbunkrDbContext context, WikidataClient client, Character character, CancellationToken cancellationToken)
    {
        var results = await client.SearchEntitiesAsync(character.Name, cancellationToken).ConfigureAwait(false);
        foreach (var result in results)
        {
            var entity = await client.GetEntityAsync(result.Qid, cancellationToken).ConfigureAwait(false);
            if (entity is not null && entity.InstanceOfQids.Contains(ComicsCharacterQid))
            {
                string? universeQid = entity.FromNarrativeUniverseQid ?? entity.TakesPlaceInFictionalUniverseQid;
                if (universeQid is not null)
                {
                    return universeQid;
                }

                return null;
            }
        }

        RecordNegativeCache(context, character.Id);
        return null;
    }

    private static async Task<(string Label, string? Description)> ResolveUniverseDetailsAsync(WikidataClient client, string qid, Dictionary<string, (string Label, string? Description)> cache, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(qid, out var cached))
        {
            return cached;
        }

        var entity = await client.GetEntityAsync(qid, cancellationToken).ConfigureAwait(false);
        var details = (Label: entity?.Label ?? qid, Description: entity?.Description);
        cache[qid] = details;
        return details;
    }

    private static void RecordNegativeCache(PaperbunkrDbContext context, int characterId)
    {
        bool already = context.ContinuityCharacterLookupNegativeCaches.Any(c => c.CharacterId == characterId);
        if (already)
        {
            return;
        }

        context.ContinuityCharacterLookupNegativeCaches.Add(new ContinuityCharacterLookupNegativeCache { CharacterId = characterId });
        context.SaveChanges();
    }

    public static void Dismiss(PaperbunkrDbContext context, int seriesId, string wikidataQid)
    {
        bool already = context.ContinuitySuggestionDismissals.Any(d => d.SeriesId == seriesId && d.WikidataQid == wikidataQid);
        if (already)
        {
            return;
        }

        context.ContinuitySuggestionDismissals.Add(new ContinuitySuggestionDismissal { SeriesId = seriesId, WikidataQid = wikidataQid });
        context.SaveChanges();
    }

    public static void Restore(PaperbunkrDbContext context, int seriesId, string wikidataQid)
    {
        var row = context.ContinuitySuggestionDismissals.FirstOrDefault(d => d.SeriesId == seriesId && d.WikidataQid == wikidataQid);
        if (row is not null)
        {
            context.ContinuitySuggestionDismissals.Remove(row);
            context.SaveChanges();
        }
    }

    public static void DismissFandom(PaperbunkrDbContext context, int seriesId, string fandomKey)
    {
        bool already = context.ContinuityFandomSuggestionDismissals.Any(d => d.SeriesId == seriesId && d.FandomKey == fandomKey);
        if (already)
        {
            return;
        }

        context.ContinuityFandomSuggestionDismissals.Add(new ContinuityFandomSuggestionDismissal { SeriesId = seriesId, FandomKey = fandomKey });
        context.SaveChanges();
    }

    public static void RestoreFandom(PaperbunkrDbContext context, int seriesId, string fandomKey)
    {
        var row = context.ContinuityFandomSuggestionDismissals.FirstOrDefault(d => d.SeriesId == seriesId && d.FandomKey == fandomKey);
        if (row is not null)
        {
            context.ContinuityFandomSuggestionDismissals.Remove(row);
            context.SaveChanges();
        }
    }
}
