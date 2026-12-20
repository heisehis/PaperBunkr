using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.App.Services;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Tests;

public sealed class VerseDbEntityProfileMappingTests
{
    [Fact]
    public async Task SearchAsync_MapsKindSpecificMatchAndUsesBoundedSearch()
    {
        string? requested = null;
        var source = Source(request =>
        {
            requested = request.RequestUri!.PathAndQuery;
            return Json("{\"data\":[{\"id\":12,\"name\":\"Skyguard\",\"slug\":\"skyguard\",\"headquarters\":\"Aerie\",\"members_count\":9}]}");
        });

        IReadOnlyList<VerseDbEntityMatch> matches = await source.SearchAsync(
            ComicMetadataEntityKind.Team, "Skyguard", CancellationToken.None);

        VerseDbEntityMatch match = Assert.Single(matches);
        Assert.Equal(ComicMetadataEntityKind.Team, match.Kind);
        Assert.Equal("12", match.Id);
        Assert.Equal("Aerie · 9 members", match.Detail);
        Assert.Equal("https://versedb.com/team/12/skyguard", match.Url);
        Assert.Equal("/api/v1/teams?q=Skyguard&page=1&limit=20", requested);
    }

    [Fact]
    public async Task CharacterProfile_PreservesFieldsCountsAliasesAndLocale()
    {
        var source = Source(_ => Json("""
            {"data":{"id":91,"name":"Night-Runner","slug":"night-runner","real_name":"Nia Vale","aliases":["Runner"],"image_url":"https://img/full.webp","images":{"profile_md":"https://img/profile.webp"},"alter_ego":["Nia Vale"],"gender":"female","is_real_person":false,"rights_status":"creator_owned","birthday":"2002-04-03","race":"Human","birth_place":"Harbor City","occupation":"Pilot","height":"5'8\"","weight":"130 lbs","citizenship":"Canadian","education":"Flight school","appearances_count":43,"series_count":7,"teams_count":2,"story_arcs_count":5,"eye_color":"Green","hair_color":"Black","powers":["Gliding","Night vision"],"weaknesses":["Bright light"],"equipment":["Wing harness"],"abilities":["Aerial combat"],"roles":["Hero"],"publisher":{"id":4,"name":"Northstar Press"},"name_i18n":{"fr":{"value":"Coureuse de nuit","reading":"Koureuse","source":"fixture"}},"aliases_i18n":{"en":["Night Runner"],"ja":["夜のランナー"]},"real_name_i18n":{"fr":{"value":"Nia Vale"}},"original_locale":"en"}}
            """));

        VerseDbEntityProfile? result = await source.GetAsync(ComicMetadataEntityKind.Character, "91", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("https://img/profile.webp", result.Profile.ImageUrl);
        Assert.Contains("Runner", result.Profile.Aliases);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Power && fact.Value == "Gliding");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Ability && fact.Value == "Aerial combat");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.AppearanceCount && fact.Count == 43);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.IsRealPerson && fact.Value == "No");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.LocalizedName
            && fact.LanguageCode == "fr" && fact.Value == "Coureuse de nuit" && fact.Detail == "Koureuse · fixture");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Alias
            && fact.LanguageCode == "en" && fact.IsOriginalLanguage);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.OriginalLanguage && fact.Value == "en");
        Assert.True(result.CanPersist);
    }

    [Fact]
    public async Task TeamProfile_MapsDatesHeadquartersAndFactualCounts()
    {
        var source = Source(_ => Json("""
            {"data":{"id":12,"name":"Skyguard","slug":"skyguard","aliases":["The Skyguard"],"formation_date":"1998-02-01","disbanded_date":"2010-01-01","headquarters":"Aerie","members_count":9,"series_count":3,"appearances_count":71,"lists_count":4,"images":{"profile_md":"https://img/team.webp"},"name_i18n":{"fr":{"value":"Gardiens du ciel"}},"aliases_i18n":{"fr":["Veilleurs"]},"original_locale":"en"}}
            """));

        VerseDbEntityProfile? result = await source.GetAsync(ComicMetadataEntityKind.Team, "12", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.FormationDate && fact.Value == "1998-02-01");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.DisbandedDate && fact.Value == "2010-01-01");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Headquarters && fact.Value == "Aerie");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.MemberCount && fact.Count == 9);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.PublicListCount && fact.Count == 4);
    }

    [Fact]
    public async Task CreatorProfile_MapsDocumentedLifeDatesLinksRolesAndAwardYear()
    {
        var source = Source(_ => Json("""
            {"data":{"id":28,"name":"R. Vale","slug":"r-vale","role":{"name":"Writer"},"roles":[{"name":"Writer"},{"name":"Artist"}],"photo_url":"https://img/creator.webp","gender":"nonbinary","birth":"1979-07-04","death":"2024-05-02","birth_place":"Brighton","country":"UK","aliases":["R.V."],"links":[{"type":"Website","url":"https://example.test"}],"awards":[{"name":"Ink Award","year":2022,"name_i18n":{"fr":{"value":"Prix Ink"}},"aliases_i18n":{"en":["Ink Prize"]},"original_locale":"en"}],"name_i18n":{"fr":{"value":"R. Val"}},"aliases_i18n":{"fr":["R.V. français"]},"original_locale":"en"}}
            """));

        VerseDbEntityProfile? result = await source.GetAsync(ComicMetadataEntityKind.Creator, "28", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("https://img/creator.webp", result.Profile.ImageUrl);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.BirthDate && fact.Value == "1979-07-04");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.DeathDate && fact.Value == "2024-05-02");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Role && fact.Value == "Artist");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Link
            && fact.Value == "https://example.test" && fact.Detail == "Website");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Award
            && fact.Value == "Ink Award" && fact.Detail == "2022");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Award
            && fact.Value == "Prix Ink" && fact.LanguageCode == "fr" && fact.IsOriginalLanguage == false);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Award
            && fact.Value == "Ink Prize" && fact.LanguageCode == "en" && fact.IsOriginalLanguage
            && fact.Detail == "Alternate name · 2022");
        Assert.DoesNotContain(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Alias && fact.Value == "Ink Prize");
    }

    [Fact]
    public async Task CreatorProfile_DoesNotDuplicateDocumentedAwardAliasAsCreatorAlias()
    {
        var source = Source(_ => Json("""
            {"data":{"id":789,"name":"Alan Moore","aliases":["Curt Vile"],"awards":[{"name":"Eisner Award","aliases_i18n":{"en":["Kodansha Comics"]},"original_locale":"en","year":1988}],"aliases_i18n":{"en":["Kodansha Comics"]},"original_locale":"en"}}
            """));

        VerseDbEntityProfile? result = await source.GetAsync(ComicMetadataEntityKind.Creator, "789", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(new[] { "Curt Vile" }, result.Profile.Aliases);
        ProfileFact creatorAlias = Assert.Single(result.Profile.Facts!, fact =>
            fact.Kind == EntityFactKind.Alias && fact.Value == "Kodansha Comics");
        Assert.Equal("en", creatorAlias.LanguageCode);
        Assert.True(creatorAlias.IsOriginalLanguage);

        ProfileFact awardAlias = Assert.Single(result.Profile.Facts!, fact =>
            fact.Kind == EntityFactKind.Award && fact.Value == "Kodansha Comics");
        Assert.Equal("Alternate name · 1988", awardAlias.Detail);
        Assert.Equal("en", awardAlias.LanguageCode);
        Assert.True(awardAlias.IsOriginalLanguage);
    }

    [Fact]
    public async Task PublisherProfile_MapsDocumentedFactsWithoutInventingCatalogCounts()
    {
        var source = Source(_ => Json("""
            {"data":{"id":5,"name":"Northstar Press","slug":"northstar","founded_year":1984,"first_published_year":1985,"website":"https://northstar.test","headquarters":"Vancouver","parent_company":"Aurora Media","status":"active","logo_url":"https://img/logo.webp","aliases":["Northstar"],"name_i18n":{"fr":{"value":"Presse Northstar"}},"aliases_i18n":{},"original_locale":"en"}}
            """));

        VerseDbEntityProfile? result = await source.GetAsync(ComicMetadataEntityKind.Publisher, "5", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("https://img/logo.webp", result.Profile.ImageUrl);
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.FoundedYear && fact.Value == "1984");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.FirstPublishedYear && fact.Value == "1985");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.ParentCompany && fact.Value == "Aurora Media");
        Assert.Contains(result.Profile.Facts!, fact => fact.Kind == EntityFactKind.Website && fact.Value == "https://northstar.test");
        Assert.DoesNotContain(result.Profile.Facts!, fact => fact.Kind is EntityFactKind.SeriesCount or EntityFactKind.CharacterCount);
    }

    [Fact]
    public async Task NoStoreProfile_IsReturnedForReviewButMarkedNonPersistable()
    {
        var source = Source(_ => Json("{\"data\":{\"id\":7,\"name\":\"Publisher\",\"aliases\":[\"Press\"],\"description\":\"Biography\"}}",
            cacheControl: "no-store, max-age=600", etag: "\"private\""));

        VerseDbEntityProfile? result = await source.GetAsync(ComicMetadataEntityKind.Publisher, "7", CancellationToken.None);

        Assert.NotNull(result);
        Assert.False(result.CanPersist);
        Assert.True(result.CacheMetadata!.NoStore);
        Assert.False(result.Profile.EffectiveCachePolicy.ShouldPersist);
        Assert.Contains("Press", result.Profile.Aliases);
    }

    [Fact]
    public async Task RelatedRoster_MapsItemsPagingRolesAndSessionOnlyPolicy()
    {
        string? requested = null;
        var source = Source(request =>
        {
            requested = request.RequestUri!.PathAndQuery;
            return Json("""
            {"data":[{"id":91,"name":"Night-Runner","slug":"night-runner","real_name":"Nia Vale","race":"Human","image_url":"https://img/character.webp","appearances_count":5400,"publisher_name":"Northstar Press","pivot_role":"Leader","pivot_joined_date":"2001-01-01","pivot_left_date":null}],"meta":{"current_page":2,"last_page":4,"total":178}}
            """, cacheControl: "no-store");
        });

        VerseDbRelatedPage? page = await source.GetRelatedPageAsync(
            ComicMetadataEntityKind.Team, "12", VerseDbRelationKind.Characters, 2, CancellationToken.None);

        Assert.NotNull(page);
        VerseDbRelatedItem item = Assert.Single(page.Items);
        Assert.Equal("/api/v1/teams/12/characters?page=2&limit=50", requested);
        Assert.Equal(2, page.Page);
        Assert.Equal(178, page.Total);
        Assert.Equal(3, page.NextPage);
        Assert.Equal(ComicMetadataEntityKind.Character, item.Kind);
        Assert.Equal("Leader", item.Role);
        Assert.Contains("Human", item.Detail!);
        Assert.Contains("Joined 2001-01-01", item.Detail);
        Assert.Contains("5400 appearances", item.Detail);
        Assert.Contains("Northstar Press", item.Detail);
        Assert.Equal("https://versedb.com/character/91/night-runner", item.Url);
        Assert.False(page.CanPersist);
        Assert.True(page.CacheMetadata.NoStore);
    }

    [Fact]
    public async Task RelatedCreatorCredits_MapsDocumentedIssueFields()
    {
        var source = Source(_ => Json("""
            {"data":[{"id":39,"slug":"issue-39","number":"4","title":"Cold Open","cover_date":"2022-11-01","series":{"name":"Northstar"}}],"meta":{"current_page":1,"last_page":1,"total":1}}
            """));

        VerseDbRelatedPage? page = await source.GetRelatedPageAsync(
            ComicMetadataEntityKind.Creator, "8", VerseDbRelationKind.Credits, 1, CancellationToken.None);

        Assert.NotNull(page);
        VerseDbRelatedItem item = Assert.Single(page!.Items);
        Assert.Equal(ComicMetadataEntityKind.Issue, item.Kind);
        Assert.Equal("Northstar · #4", item.Name);
        Assert.Equal("Cold Open · 2022-11-01", item.Detail);
        Assert.Null(item.Role);
        Assert.Equal("39", item.Id);
    }

    [Fact]
    public async Task RelatedCreatorSeries_PreservesCreatorSpecificIssueCount()
    {
        var source = Source(_ => Json("""
            {"data":[{"id":123,"name":"The Amazing Spider-Man","start_year":2018,"publisher_name":"Marvel","creator_issues_count":12,"cached_issues_count":94}],"meta":{"current_page":1,"last_page":1,"total":1}}
            """));

        VerseDbRelatedPage? page = await source.GetRelatedPageAsync(
            ComicMetadataEntityKind.Creator, "8", VerseDbRelationKind.Series, 1, CancellationToken.None);

        Assert.NotNull(page);
        var item = Assert.Single(page!.Items);
        Assert.Equal("2018 · Marvel · 12 credited issues · 94 issues", item.Detail);
    }

    [Fact]
    public async Task Location_RemainsUnsupportedForSearchDetailAndRelations()
    {
        bool requested = false;
        var source = Source(_ =>
        {
            requested = true;
            return Json("{}");
        });

        Assert.Empty(await source.SearchAsync(ComicMetadataEntityKind.Location, "Gotham", CancellationToken.None));
        Assert.Null(await source.GetAsync(ComicMetadataEntityKind.Location, "4", CancellationToken.None));
        Assert.Null(await source.GetRelatedPageAsync(
            ComicMetadataEntityKind.Location, "4", VerseDbRelationKind.Characters, 1, CancellationToken.None));
        Assert.False(requested);
    }

    private static VerseDbEntityProfileSource Source(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new VerseDbClient(new HttpClient(new DelegateHandler(respond)), "test-" + Guid.NewGuid().ToString("N")));

    private static HttpResponseMessage Json(string body, string? cacheControl = null, string? etag = null)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (cacheControl is not null) response.Headers.TryAddWithoutValidation("Cache-Control", cacheControl);
        if (etag is not null) response.Headers.TryAddWithoutValidation("ETag", etag);
        return response;
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
