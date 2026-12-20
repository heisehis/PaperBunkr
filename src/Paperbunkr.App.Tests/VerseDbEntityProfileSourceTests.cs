using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Xunit;

namespace Paperbunkr.App.Tests;

public sealed class VerseDbEntityProfileSourceTests
{
    [Fact]
    public async Task CharacterProfile_MapsSheetFieldsCountsAndLocalizedNames()
    {
        var source = Source("""{"data":{"id":91,"name":"Night-Runner","slug":"night-runner","real_name":"Nia Vale","aliases":["Runner"],"image_url":"https://img/full.webp","images":{"profile_md":"https://img/profile.webp"},"alter_ego":["Nia Vale"],"gender":"female","is_real_person":false,"rights_status":"creator_owned","birthday":"2002-04-03","race":"Human","birth_place":"Harbor City","occupation":"Pilot","height":"5'8\"","weight":"130 lbs","citizenship":"Canadian","education":"Flight school","appearances_count":43,"series_count":7,"teams_count":2,"story_arcs_count":5,"eye_color":"Green","hair_color":"Black","powers":["Gliding","Night vision"],"weaknesses":["Bright light"],"equipment":["Wing harness"],"abilities":["Aerial combat"],"roles":["Hero"],"publisher":{"id":4,"name":"Northstar Press"},"name_i18n":{"fr":{"value":"Coureuse de nuit","reading":"Koureuse"}},"aliases_i18n":{"ja":["夜のランナー"]},"real_name_i18n":{"fr":{"value":"Nia Vale"}},"original_locale":"en"}}""");

        var profile = await source.GetAsync(ComicMetadataEntityKind.Character, "91", CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal("91", profile.Id);
        Assert.Equal("https://img/profile.webp", profile.Profile.ImageUrl);
        Assert.Contains("Runner", profile.Profile.Aliases);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Power && fact.Value == "Gliding");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Ability && fact.Value == "Aerial combat");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.AppearanceCount && fact.Count == 43);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.LocalizedName
            && fact.LanguageCode == "fr" && fact.Value == "Coureuse de nuit" && fact.Detail == "Koureuse");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Alias
            && fact.LanguageCode == "ja" && fact.IsOriginalLanguage == false);
    }

    [Fact]
    public async Task TeamProfile_MapsFormationRosterAndRelationshipCounts()
    {
        var source = Source("""{"data":{"id":12,"name":"Skyguard","slug":"skyguard","aliases":["The Skyguard"],"formation_date":"1998-02-01","disbanded_date":null,"headquarters":"Aerie","members_count":9,"series_count":3,"appearances_count":71,"lists_count":4,"images":{"profile_md":"https://img/team.webp"},"name_i18n":{"fr":{"value":"Gardiens du ciel"}},"aliases_i18n":{"fr":["Veilleurs" ]},"original_locale":"en"}}""");

        var profile = await source.GetAsync(ComicMetadataEntityKind.Team, "12", CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.FormationDate && fact.Value == "1998-02-01");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.MemberCount && fact.Count == 9);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.PublicListCount && fact.Count == 4);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.LocalizedName && fact.LanguageCode == "fr");
    }

    [Fact]
    public async Task CreatorProfile_MapsRolesLifeDatesLinksAwardsAndLanguage()
    {
        var source = Source("""{"data":{"id":28,"name":"R. Vale","slug":"r-vale","role":{"name":"Writer"},"roles":[{"name":"Writer"},{"name":"Artist"}],"photo_url":"https://img/creator.webp","gender":"nonbinary","birth":"1979-07-04","death":null,"birth_place":"Brighton","country":"UK","aliases":["R.V."],"links":[{"type":"Website","url":"https://example.test"}],"awards":[{"name":"Ink Award","year":2022,"name_i18n":{"fr":{"value":"Prix Ink"}},"original_locale":"en"}],"name_i18n":{"fr":{"value":"R. Val"}},"aliases_i18n":{"fr":["R.V. français"]},"original_locale":"en"}}""");

        var profile = await source.GetAsync(ComicMetadataEntityKind.Creator, "28", CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal("https://img/creator.webp", profile.Profile.ImageUrl);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.BirthDate && fact.Value == "1979-07-04");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Role && fact.Value == "Artist");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Link
            && fact.Value == "https://example.test" && fact.Detail == "Website");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Award && fact.Value == "Ink Award" && fact.Detail == "2022");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Alias && fact.LanguageCode == "fr");
    }

    [Fact]
    public async Task PublisherProfile_MapsFactsAndDoesNotInventSeriesCounts()
    {
        var source = Source("""{"data":{"id":5,"name":"Northstar Press","slug":"northstar","founded_year":1984,"first_published_year":1985,"website":"https://northstar.test","headquarters":"Vancouver","parent_company":"Aurora Media","status":"active","logo_url":"https://img/logo.webp","aliases":["Northstar"],"name_i18n":{"fr":{"value":"Presse Northstar"}},"aliases_i18n":{},"original_locale":"en"}}""");

        var profile = await source.GetAsync(ComicMetadataEntityKind.Publisher, "5", CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal("https://img/logo.webp", profile.Profile.ImageUrl);
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.FoundedYear && fact.Value == "1984");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.FirstPublishedYear && fact.Value == "1985");
        Assert.Contains(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.Website && fact.Value == "https://northstar.test");
        Assert.DoesNotContain(profile.Profile.Facts!, fact => fact.Kind == EntityFactKind.SeriesCount);
    }

    [Fact]
    public async Task SearchAndDetail_UseKindSpecificVerseDbResources()
    {
        string? requested = null;
        var handler = new DelegateHandler(request =>
        {
            requested = request.RequestUri!.AbsolutePath + request.RequestUri.Query;
            return Response("""{"data":[{"id":3,"name":"Match","slug":"match","headquarters":"New York","members_count":5}]}""");
        });
        var client = new VerseDbClient(new HttpClient(handler), "test-" + Guid.NewGuid().ToString("N"));
        var source = new VerseDbEntityProfileSource(client);

        var matches = await source.SearchAsync(ComicMetadataEntityKind.Team, "Match", CancellationToken.None);

        Assert.Single(matches);
        Assert.Equal("/api/v1/teams?q=Match&page=1&limit=20", requested);
        Assert.Equal("New York · 5 members", matches[0].Detail);
    }

    [Fact]
    public async Task Location_IsNotSearchableThroughVerseDb()
    {
        bool requested = false;
        var handler = new DelegateHandler(_ =>
        {
            requested = true;
            return Response("{} ");
        });
        var source = new VerseDbEntityProfileSource(new VerseDbClient(new HttpClient(handler), "test-" + Guid.NewGuid().ToString("N")));

        var matches = await source.SearchAsync(ComicMetadataEntityKind.Location, "Gotham", CancellationToken.None);

        Assert.Empty(matches);
        Assert.False(requested);
    }

    [Fact]
    public async Task NoStoreProfile_IsTransientAndMarkedNonPersistable()
    {
        var source = Source("""{"data":{"id":7,"name":"Publisher","slug":"publisher","status":"active"}}""", noStore: true);

        var profile = await source.GetAsync(ComicMetadataEntityKind.Publisher, "7", CancellationToken.None);

        Assert.NotNull(profile);
        Assert.False(profile.CanPersist);
        Assert.True(profile.CacheMetadata!.NoStore);
    }

    [Theory]
    [InlineData(ComicMetadataEntityKind.Character, VerseDbRelationKind.Teams, "characters/77/teams")]
    [InlineData(ComicMetadataEntityKind.Team, VerseDbRelationKind.Characters, "teams/77/characters")]
    [InlineData(ComicMetadataEntityKind.Team, VerseDbRelationKind.Series, "teams/77/series")]
    [InlineData(ComicMetadataEntityKind.Creator, VerseDbRelationKind.Credits, "creators/77/issues")]
    [InlineData(ComicMetadataEntityKind.Creator, VerseDbRelationKind.Series, "creators/77/series")]
    [InlineData(ComicMetadataEntityKind.Publisher, VerseDbRelationKind.Series, "series?publisher_id=77")]
    [InlineData(ComicMetadataEntityKind.Publisher, VerseDbRelationKind.Characters, "publishers/77/characters")]
    public async Task RelatedLists_UseApprovedEndpointsAndPageLimits(ComicMetadataEntityKind kind,
        VerseDbRelationKind relation, string expectedPath)
    {
        string? requested = null;
        var handler = new DelegateHandler(request =>
        {
            requested = request.RequestUri!.PathAndQuery;
            return Response("""{"data":[],"meta":{"current_page":2,"last_page":3,"per_page":50,"total":137}}""");
        });
        var source = new VerseDbEntityProfileSource(new VerseDbClient(new HttpClient(handler), "test-" + Guid.NewGuid().ToString("N")));

        var page = await source.GetRelatedPageAsync(kind, "77", relation, 2, CancellationToken.None);

        Assert.NotNull(page);
        Assert.StartsWith("/api/v1/" + expectedPath, requested, StringComparison.Ordinal);
        Assert.EndsWith("page=2&limit=50", requested, StringComparison.Ordinal);
        Assert.Equal(137, page.Total);
        Assert.Equal(3, page.NextPage);
    }

    [Fact]
    public async Task RelatedCredits_MapIssuesWithoutInferringLocalReadState()
    {
        var source = new VerseDbEntityProfileSource(new VerseDbClient(new HttpClient(new DelegateHandler(_ =>
            Response("""{"data":[{"id":39,"slug":"issue-39","issue_number":"4","title":"Cold Open","cover_date":"2022-11-01","series":{"name":"Northstar"}}],"meta":{"current_page":1,"last_page":1,"total":1}}"""))),
            "test-" + Guid.NewGuid().ToString("N")));

        var page = await source.GetRelatedPageAsync(ComicMetadataEntityKind.Creator, "8", VerseDbRelationKind.Credits, 1,
            CancellationToken.None);

        Assert.NotNull(page);
        var item = Assert.Single(page.Items);
        Assert.Equal(ComicMetadataEntityKind.Issue, item.Kind);
        Assert.Equal("Northstar · #4", item.Name);
        Assert.Equal("Cold Open · 2022-11-01", item.Detail);
        Assert.Equal("39", item.Id);
    }

    private static VerseDbEntityProfileSource Source(string json, bool noStore = false)
    {
        var handler = new DelegateHandler(_ =>
        {
            var response = Response(json);
            if (noStore) response.Headers.TryAddWithoutValidation("Cache-Control", "no-store");
            return response;
        });
        return new VerseDbEntityProfileSource(new VerseDbClient(new HttpClient(handler), "test-" + Guid.NewGuid().ToString("N")));
    }

    private static HttpResponseMessage Response(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
    };

    private sealed class DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response(request));
    }
}
