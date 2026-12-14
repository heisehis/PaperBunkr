using System.Net;
using System.Net.Http;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests.ComicVine;

public class MetronClientTests
{
    private sealed class FakeHandler(Func<HttpRequestMessage, (HttpStatusCode Status, string Body)> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var (status, body) = respond(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static (MetronClient Client, FakeHandler Handler) Make(Func<HttpRequestMessage, (HttpStatusCode, string)> respond)
    {
        var handler = new FakeHandler(respond);
        return (new MetronClient("reader", "pw", ComicVineRequestPriority.High, new HttpClient(handler)), handler);
    }

    private static string Page(string results, string? next = null) =>
        $$"""{"count":1,"next":{{(next is null ? "null" : "\"" + next + "\"")}},"previous":null,"results":{{results}}}""";

    private const string SeriesRow = """
        {"id":{0},"series":"{1}","year_began":{2},"year_end":null,"volume":1,"issue_count":{3},"publisher":{"id":1,"name":"Marvel"},"series_type":{"id":1,"name":"Ongoing Series"},"cv_id":null,"gcd_id":null,"modified":"2026-01-01T00:00:00Z"}
        """;

    private static string Series(int id, string display, int year, int count) =>
        SeriesRow.Replace("{0}", id.ToString()).Replace("{1}", display).Replace("{2}", year.ToString()).Replace("{3}", count.ToString());

    [Fact]
    public async Task SearchVolumes_ReadsTheYearARunEnded_WhenMetronHasOne()
    {
        string ended = Series(1, "Batman (2016)", 2016, 150).Replace("\"year_end\":null", "\"year_end\":2021");
        var (client, _) = Make(_ => (HttpStatusCode.OK, Page("[" + ended + "," + Series(2, "Batman (2027)", 2027, 3) + "]")));

        var volumes = await ((IComicVineVolumeSearch)client).SearchVolumesAsync("Batman", 10, CancellationToken.None);

        Assert.Equal(2021, volumes.Single(v => v.Id == 1).EndYear);
        Assert.Null(volumes.Single(v => v.Id == 2).EndYear);
    }

    [Fact]
    public async Task SearchUniverses_SearchesByNameAndReturnsSelectableIdentityDetails()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK,
            Page("[{\"id\":42,\"name\":\"Earth-616\",\"designation\":\"616\",\"publisher\":{\"id\":1,\"name\":\"Marvel\"},\"desc\":\"The main Marvel Universe.\"}]")));

        var universes = await ((Paperbunkr.Data.Metadata.IMetronUniverses)client).SearchUniversesAsync("Earth-616", CancellationToken.None);

        Assert.Equal(new Paperbunkr.Data.Metadata.MetronUniverseInfo(42, "Earth-616", "616", "Marvel", "The main Marvel Universe."), Assert.Single(universes));
        Assert.Contains("/universe/?name=Earth-616", handler.Requests[0].RequestUri!.OriginalString);
        Assert.Contains("/universe/?designation=Earth-616", handler.Requests[1].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task GetUniverse_ReadsNameDesignationPublisherAndDescription()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK,
            "{\"id\":42,\"name\":\"Earth-616\",\"designation\":\"616\",\"publisher\":{\"id\":1,\"name\":\"Marvel\"},\"desc\":\"The main Marvel Universe.\"}"));

        var universe = await client.GetUniverseAsync(42, CancellationToken.None);

        Assert.Equal(new Paperbunkr.Data.Metadata.MetronUniverseInfo(42, "Earth-616", "616", "Marvel", "The main Marvel Universe."), universe);
        Assert.EndsWith("/universe/42/", handler.Requests[0].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task SearchVolumes_MapsSeriesRows_StripsTheYearFromTheName_AndSendsBasicAuth()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("[" + Series(10, "Captain America (2018)", 2018, 30) + "," + Series(11, "Captain America (1968)", 1968, 355) + "]")));

        var volumes = await ((IComicVineVolumeSearch)client).SearchVolumesAsync("Captain America", 100, CancellationToken.None);

        Assert.Equal(2, volumes.Count);
        Assert.Equal(new ComicVineVolume(11, "Captain America", "Marvel", 1968, 355, null), volumes[0]);
        Assert.Equal("Captain America", volumes[1].Name);
        Assert.Null(volumes[0].ImageUrl);
        var request = handler.Requests[0];
        Assert.Contains("/series/?name=Captain%20America", request.RequestUri!.OriginalString);
        Assert.Equal("Basic", request.Headers.Authorization!.Scheme);
        Assert.Equal(Convert.ToBase64String("reader:pw"u8.ToArray()), request.Headers.Authorization.Parameter);
        Assert.Equal(ComicProvider.Metron, client.Kind);
    }

    [Theory]
    [InlineData("Captain America (2018)", 2018, "Captain America")]
    [InlineData("Captain America TPB (2018)", 2018, "Captain America TPB")]
    [InlineData("Batman (2016) Digital", 2016, "Batman Digital")]
    [InlineData("Batman (2016)", 2020, "Batman (2016)")]
    [InlineData("Spawn", 1992, "Spawn")]
    public void CleanName_RemovesOnlyTheYearMetronAppended(string display, int year, string expected) =>
        Assert.Equal(expected, MetronClient.CleanName(display, year));

    [Fact]
    public async Task SearchVolumes_FollowsThePagination_UntilTheCap()
    {
        var (client, handler) = Make(request =>
        {
            bool second = request.RequestUri!.OriginalString.Contains("page=2");
            return (HttpStatusCode.OK, second
                ? Page("[" + Series(3, "Spawn Zero (1999)", 1999, 5) + "]")
                : Page("[" + Series(1, "Spawn (1992)", 1992, 300) + "," + Series(2, "Spawn (2016)", 2016, 20) + "]", "https://metron.cloud/api/series/?name=Spawn&page=2"));
        });

        var all = await ((IComicVineVolumeSearch)client).SearchVolumesAsync("Spawn", 300, CancellationToken.None);
        Assert.Equal(new[] { 1, 2, 3 }, all.Select(v => v.Id));
        Assert.Equal(2, handler.Requests.Count);

        var (endless, endlessHandler) = Make(_ => (HttpStatusCode.OK, Page("[" + Series(1, "A (2000)", 2000, 9) + "," + Series(2, "B (2001)", 2001, 8) + "]", "https://metron.cloud/api/series/?page=2")));
        var some = await ((IComicVineVolumeSearch)endless).SearchVolumesAsync("x", 2, CancellationToken.None);
        Assert.Equal(2, some.Count);
        Assert.Equal(10, endlessHandler.Requests.Count);
    }

    [Fact]
    public async Task SearchVolumes_ReadsPastTheCap_AndKeepsTheExactTitleThatSortsLate()
    {
        var (client, handler) = Make(request => (HttpStatusCode.OK, request.RequestUri!.OriginalString.Contains("page=2")
            ? Page("[" + Series(30, "Spider-Man (2027)", 2027, 2) + "," + Series(31, "Spider-Man Noir (2020)", 2020, 5) + "]")
            : Page("[" + Series(10, "Amazing Spider-Man (1963)", 1963, 900) + "," + Series(11, "Deadpool / Spider-Man (2016)", 2016, 50) + "]",
                "https://metron.cloud/api/series/?name=Spider-Man&page=2")));

        var volumes = await ((IComicVineVolumeSearch)client).SearchVolumesAsync("Spider-Man", 2, CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(new[] { 30, 10 }, volumes.Select(v => v.Id));
    }

    [Fact]
    public async Task SearchVolumes_StopsOnceThePageHasMovedPastTheExactTitles()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page(
            "[" + Series(1, "Absolute Batman (2024)", 2024, 20) + "," + Series(2, "Batman (1940)", 1940, 713) + "," + Series(3, "Batman (2027)", 2027, 3) + ","
            + Series(4, "Batman Beyond (2016)", 2016, 50) + "]", "https://metron.cloud/api/series/?name=Batman&page=2")));

        var volumes = await ((IComicVineVolumeSearch)client).SearchVolumesAsync("Batman", 100, CancellationToken.None);

        Assert.Single(handler.Requests);
        Assert.Equal(new[] { 2, 3 }, volumes.Take(2).Select(v => v.Id).Order());
    }

    [Fact]
    public async Task SearchVolumes_StopsWhenAPageStartsBeyondTheTitleWithoutHavingSeenIt()
    {
        var (client, handler) = Make(request => (HttpStatusCode.OK, request.RequestUri!.OriginalString.Contains("page=2")
            ? Page("[" + Series(9, "Thor (2020)", 2020, 30) + "]", "https://metron.cloud/api/series/?name=Spawn&page=3")
            : Page("[" + Series(8, "Hellspawn (2000)", 2000, 16) + "]", "https://metron.cloud/api/series/?name=Spawn&page=2")));

        var volumes = await ((IComicVineVolumeSearch)client).SearchVolumesAsync("Spawn", 100, CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(2, volumes.Count);
    }

    [Fact]
    public async Task GetVolumeIssues_ReadsTheIssueList_WithNumbersDatesAndCovers()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("""
            [{"id":900,"series":{"id":10,"name":"Captain America","volume":1,"year_began":2018},"number":"1","issue":"Captain America (2018) #1","cover_date":"2018-07-01","store_date":"2018-05-09","image":"https://x/1.jpg","cover_hash":"abc","modified":"2026-01-01T00:00:00Z"},
             {"id":901,"series":{"id":10,"name":"Captain America","volume":1,"year_began":2018},"number":"2","issue":"Captain America (2018) #2","cover_date":"2018-08-01","store_date":null,"image":null,"cover_hash":null,"modified":"2026-01-01T00:00:00Z"}]
            """)));

        var issues = await client.GetVolumeIssuesAsync(10, CancellationToken.None);

        Assert.Equal(2, issues.Count);
        Assert.Equal(new ComicVineIssue(900, "1", null, new DateTime(2018, 5, 9), new DateTime(2018, 7, 1), "https://x/1.jpg", 10, "abc"), issues[0]);
        Assert.Null(issues[1].StoreDate);
        Assert.Contains("/series/10/issue_list/", handler.Requests[0].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task GetStoryArcIssues_ReadsIdsNumbersAndBothDates_FromTheArcIssueList()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("""
            [{"id":900,"number":"1","cover_date":"2018-07-01","store_date":"2018-05-09"},
             {"id":950,"number":"7","cover_date":"2018-09-01","store_date":null}]
            """)));

        var issues = await client.GetStoryArcIssuesAsync(33, CancellationToken.None);

        Assert.Equal(new[]
        {
            new Paperbunkr.Data.ComicVine.Scraping.StoryArcIssue(900, "1", "2018-05-09", "2018-07-01"),
            new Paperbunkr.Data.ComicVine.Scraping.StoryArcIssue(950, "7", null, "2018-09-01"),
        }, issues);
        Assert.Contains("/arc/33/issue_list/", handler.Requests[0].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task GetIssueDetails_MapsCreditsRolesToPaperbunkrFields_AndEverythingElse()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, """
            {"id":900,"publisher":{"id":1,"name":"Marvel"},"series":{"id":10,"name":"Captain America","volume":1,"year_began":2018},"number":"1","title":"","name":["Winter Soldier","Coda"],
             "cover_date":"2018-07-01","store_date":"2018-05-09","desc":"<p>Steve &amp; Bucky.</p>","image":"https://x/1.jpg","resource_url":"https://metron.cloud/issue/900/",
             "arcs":[{"id":5,"name":"Winter Arc","modified":"x"}],
             "credits":[{"id":1,"creator":"Ta-Nehisi Coates","role":[{"id":1,"name":"Writer"}]},
                        {"id":2,"creator":"Leinil Yu","role":[{"id":2,"name":"Penciller"},{"id":3,"name":"Inker"}]},
                        {"id":3,"creator":"Someone","role":[{"id":9,"name":"Translator"}]}],
             "characters":[{"id":7,"name":"Captain America","modified":"x"}],"teams":[{"id":8,"name":"Avengers","modified":"x"}],"universes":[],"cv_id":null}
            """));

        var details = await client.GetIssueDetailsAsync(900, CancellationToken.None);

        Assert.NotNull(details);
        Assert.Equal(900, details!.Id);
        Assert.Equal(10, details.VolumeId);
        Assert.Equal("Captain America", details.VolumeName);
        Assert.Equal("1", details.IssueNumber);
        Assert.Equal("Winter Soldier / Coda", details.Title);
        Assert.Equal(new ComicVineDatePart(2018, 7, 1), details.PublishedDate);
        Assert.Equal(new ComicVineDatePart(2018, 5, 9), details.ReleasedDate);
        Assert.Equal("Steve & Bucky.", details.Summary);
        Assert.Equal(new[] { new ComicVineIdName(5, "Winter Arc") }, details.StoryArcs);
        Assert.Equal(new[] { new ComicVineIdName(7, "Captain America") }, details.Characters);
        Assert.Equal(new[] { new ComicVineIdName(8, "Avengers") }, details.Teams);
        Assert.Empty(details.Locations);
        Assert.Contains(new ComicVineCredit("Ta-Nehisi Coates", "Writer", CreatorExternalId: 1, RoleExternalId: 1), details.Credits);
        Assert.Contains(new ComicVineCredit("Leinil Yu", "Penciller", CreatorExternalId: 2, RoleExternalId: 2), details.Credits);
        Assert.Contains(new ComicVineCredit("Leinil Yu", "Inker", CreatorExternalId: 2, RoleExternalId: 3), details.Credits);
        Assert.Contains(new ComicVineCredit("Someone", "Translator", CreatorExternalId: 3, RoleExternalId: 9), details.Credits);
        Assert.Contains("/issue/900/", handler.Requests[0].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task GetIssueDetails_MapsUniversesRatingIsbnUpcImprintVariantsAndRatings_AndNestedSeriesGenre()
    {
        var (client, _) = Make(_ => (HttpStatusCode.OK, """
            {"id":900,"series":{"id":10,"name":"Captain America","volume":1,"year_began":2018,"genres":[{"id":1,"name":"Superhero"}]},
             "number":"1","title":"Winter Soldier","cover_date":"2018-07-01","store_date":"2018-05-09","desc":"Steve.",
             "arcs":[],"credits":[],"characters":[],"teams":[],"imprint":{"id":3,"name":"Vertigo"},
             "universes":[{"id":21,"name":"Earth-616"}],"rating":{"id":2,"name":"Teen"},"isbn":"978-1-2345-6789-0","upc":"012345678905",
             "average_rating":"4.25","rating_count":12,
             "variants":[{"name":"2nd Print Variant","sku":"","upc":"","image":"https://x/variant1.jpg"}],"cv_id":null}
            """));

        var details = await client.GetIssueDetailsAsync(900, CancellationToken.None);

        Assert.NotNull(details);
        Assert.Equal(new[] { new ComicVineIdName(21, "Earth-616") }, details!.Universes);
        Assert.Equal("Teen", details.AgeRating);
        Assert.Equal("978-1-2345-6789-0", details.Isbn);
        Assert.Equal("012345678905", details.Upc);
        Assert.Equal(new[] { "Superhero" }, details.Genres);
        Assert.Equal("Vertigo", details.Imprint);
        Assert.Equal(4.25, details.AverageRating);
        Assert.Equal(12, details.RatingCount);
        Assert.Equal(new[] { new ComicVineVariantCover("2nd Print Variant", "https://x/variant1.jpg") }, details.Variants);
    }

    [Fact]
    public async Task GetReleases_QueriesTheStoreDateWindow_FollowsPages_AndSkipsRowsWithoutADate()
    {
        var (client, handler) = Make(request =>
        {
            bool second = request.RequestUri!.OriginalString.Contains("page=2");
            return (HttpStatusCode.OK, second
                ? Page("""[{"id":903,"series":{"id":20,"name":"Batman","volume":3,"year_began":2016},"number":"1","issue":"Batman #1","cover_date":"2026-11-01","store_date":"2026-10-07","image":null,"cover_hash":null,"modified":"x"}]""")
                : Page("""
                    [{"id":901,"series":{"id":10,"name":"Spawn","volume":1,"year_began":1992},"number":"350","issue":"Spawn #350","cover_date":"2026-10-01","store_date":"2026-09-30","image":"https://x/s.jpg","cover_hash":"a","modified":"x"},
                     {"id":902,"series":{"id":10,"name":"Spawn","volume":1,"year_began":1992},"number":"351","issue":"Spawn #351","cover_date":"2026-10-01","store_date":null,"image":null,"cover_hash":null,"modified":"x"}]
                    """, "https://metron.cloud/api/issue/?page=2"));
        });

        var releases = await ((IPullListSource)client).GetReleasesAsync(new DateTime(2026, 9, 23), new DateTime(2026, 10, 21), CancellationToken.None);

        Assert.Equal(new[] { 901, 903 }, releases.Select(r => r.IssueId));
        Assert.Equal(new PullListEntry(901, 10, "Spawn", "350", new DateTime(2026, 9, 30), new DateTime(2026, 10, 1), "https://x/s.jpg"), releases[0]);
        var first = handler.Requests[0].RequestUri!.OriginalString;
        Assert.Contains("/issue/?", first);
        Assert.Contains("store_date_range_after=2026-09-23", first);
        Assert.Contains("store_date_range_before=2026-10-21", first);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GetSeriesInfo_ReadsPublisherYearAndTheComicVineId()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, """{"id":10,"name":"Spawn","sort_name":"Spawn","volume":1,"year_began":1992,"publisher":{"id":3,"name":"Image"},"cv_id":4321,"gcd_id":null}"""));
        var info = await ((IPullListSource)client).GetSeriesInfoAsync(10, CancellationToken.None);
        Assert.Equal(new PullListSeriesInfo(10, "Spawn", "Image", 1992, 4321), info);
        Assert.Contains("/series/10/", handler.Requests[0].RequestUri!.OriginalString);

        var (noCv, _) = Make(_ => (HttpStatusCode.OK, """{"id":11,"name":"Batman (2016)","year_began":2016,"publisher":{"id":1,"name":"DC Comics"},"cv_id":null}"""));
        var plain = await ((IPullListSource)noCv).GetSeriesInfoAsync(11, CancellationToken.None);
        Assert.Null(plain!.ComicVineId);
        Assert.Equal("Batman", plain.Name);

        var (missing, _) = Make(_ => (HttpStatusCode.NotFound, "{}"));
        Assert.Null(await ((IPullListSource)missing).GetSeriesInfoAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Errors_ReuseComicVinesNumbering_SoCallersTreatBothProvidersAlike()
    {
        MetronClient.RetryDelay = TimeSpan.Zero;
        try
        {
            static async Task<ComicVineException> Failure(HttpStatusCode status)
            {
                var (client, _) = Make(_ => (status, "{}"));
                return await Assert.ThrowsAsync<ComicVineException>(() => client.GetVolumeIssuesAsync(1, CancellationToken.None));
            }

            Assert.Equal(100, (await Failure(HttpStatusCode.Unauthorized)).ApiStatusCode);
            Assert.Equal(100, (await Failure(HttpStatusCode.Forbidden)).ApiStatusCode);
            Assert.Equal(107, (await Failure(HttpStatusCode.TooManyRequests)).ApiStatusCode);
            Assert.Null((await Failure(HttpStatusCode.InternalServerError)).ApiStatusCode);

            var (notFound, _) = Make(_ => (HttpStatusCode.NotFound, "{}"));
            Assert.Null(await notFound.GetIssueDetailsAsync(1, CancellationToken.None));
            Assert.Null(await notFound.GetVolumeAsync(1, CancellationToken.None));
        }
        finally
        {
            MetronClient.RetryDelay = TimeSpan.FromMilliseconds(2500);
        }
    }

    [Fact]
    public async Task GetAsync_RetriesOnceOnTransientFailure_ThenSucceeds()
    {
        MetronClient.RetryDelay = TimeSpan.Zero;
        try
        {
            int calls = 0;
            var (client, handler) = Make(_ =>
            {
                calls++;
                return calls == 1 ? (HttpStatusCode.InternalServerError, "boom") : (HttpStatusCode.OK, Page("[]"));
            });

            var issues = await client.GetVolumeIssuesAsync(1, CancellationToken.None);

            Assert.Empty(issues);
            Assert.Equal(2, handler.Requests.Count);
        }
        finally
        {
            MetronClient.RetryDelay = TimeSpan.FromMilliseconds(2500);
        }
    }

    [Fact]
    public async Task GetAsync_ARealHttpRejection_IsNotRetried_ItsARealAnswer()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.NotFound, ""));

        await Assert.ThrowsAsync<ComicVineException>(() => client.GetVolumeIssuesAsync(1, CancellationToken.None));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SeriesModifiedSince_SendsTheMoment_AndMapsEachChangedSeries()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("[" + Series(10, "Captain America (2018)", 2018, 30) + "," + Series(11, "Spawn (1992)", 1992, 355) + "]")));

        var changed = await client.GetSeriesModifiedSinceAsync(new DateTime(2026, 9, 19, 8, 30, 0, DateTimeKind.Utc), CancellationToken.None);

        Assert.Equal(new[] { 10, 11 }, changed!.Keys.OrderBy(k => k));
        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), changed[10]);
        Assert.Contains("/series/?modified_gt=2026-09-19T08%3A30%3A00Z", handler.Requests[0].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task SeriesModifiedSince_PastThePageCap_SaysItCannotTell()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("[" + Series(10, "Captain America (2018)", 2018, 30) + "]", next: "https://metron.cloud/api/series/?modified_gt=x&page=2")));

        Assert.Null(await client.GetSeriesModifiedSinceAsync(DateTime.UtcNow.AddDays(-30), CancellationToken.None));
        Assert.Equal(5, handler.Requests.Count);
    }

    private const string IssueRow = """
        {"id":{0},"series":{"id":{1},"name":"Asgardians of the Galaxy","volume":1,"year_began":2018},"number":"1","issue":"Asgardians of the Galaxy (2018) #1","cover_date":"2018-11-01","store_date":"2018-09-05","image":"https://static.metron.cloud/media/issue/x.jpg","cover_hash":"c585eb18bf1e5423","modified":"2024-12-28T13:27:10.206628-05:00"}
        """;

    private static string Issue(int id, int seriesId) => IssueRow.Replace("{0}", id.ToString()).Replace("{1}", seriesId.ToString());

    [Fact]
    public async Task GetUniverseSeries_FallsBackToExactIssueUniverseFilter_WhenReverseSeriesFilterIsEmpty()
    {
        var (client, handler) = Make(request => request.RequestUri!.AbsolutePath.EndsWith("/series/")
            ? (HttpStatusCode.OK, Page("[]"))
            : (HttpStatusCode.OK, Page("[" + Issue(50, 15).Replace("\"name\":\"Asgardians of the Galaxy\"", "\"series\":\"Asgardians of the Galaxy\"") + "," + Issue(51, 15).Replace("\"name\":\"Asgardians of the Galaxy\"", "\"series\":\"Asgardians of the Galaxy\"") + "]")));

        var series = await client.GetUniverseSeriesAsync(6160, CancellationToken.None);

        var match = Assert.Single(series);
        Assert.Equal(new MetronUniverseSeries(15, "Asgardians of the Galaxy", "2018"), match);
        Assert.EndsWith("/series/?universe_id=6160", handler.Requests[0].RequestUri!.OriginalString);
        Assert.EndsWith("/issue/?universe_id=6160", handler.Requests[1].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task GetUniverseSeries_ReadsMetronSeriesListTitleField()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("""[{"id":15,"series":"Asgardians of the Galaxy","year_began":2018}]""")));

        var result = Assert.Single(await client.GetUniverseSeriesAsync(6160, CancellationToken.None));

        Assert.Equal(new MetronUniverseSeries(15, "Asgardians of the Galaxy", "2018"), result);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetUniverseSeries_PreservesComicVineAndGcdIdentityBridges()
    {
        var (client, _) = Make(_ => (HttpStatusCode.OK, Page("""[{"id":15,"series":"Asgardians of the Galaxy","year_began":2018,"cv_id":12345,"gcd_id":"6789"}]""")));

        var result = Assert.Single(await client.GetUniverseSeriesAsync(6160, CancellationToken.None));

        Assert.Equal(12345, result.ComicVineId);
        Assert.Equal(6789, result.GcdId);
    }

    [Fact]
    public async Task GetUniverseSeries_FallbackPreservesComicVineAndGcdIdentityBridges()
    {
        var (client, _) = Make(request => request.RequestUri!.AbsolutePath.EndsWith("/series/")
            ? (HttpStatusCode.OK, Page("[]"))
            : (HttpStatusCode.OK, Page("""[{"id":50,"series":{"id":15,"name":"Asgardians of the Galaxy","year_began":2018,"cv_id":12345,"gcd_id":6789}}]""")));

        var result = Assert.Single(await client.GetUniverseSeriesAsync(6160, CancellationToken.None));

        Assert.Equal(new MetronUniverseSeries(15, "Asgardians of the Galaxy", "2018", 12345, 6789), result);
    }

    [Fact]
    public async Task FindSeriesByComicVineId_UsesExactMetronSeriesFilter()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("""[{"id":15,"series":"Asgardians of the Galaxy","year_began":2018}]""")));

        var match = Assert.Single(await client.FindSeriesByComicVineIdAsync(12345, CancellationToken.None));

        Assert.Equal(new ComicSeriesHit(15), match);
        Assert.EndsWith("/series/?cv_id=12345", handler.Requests[0].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task FindIssuesByComicVineId_AndByUpc_UseTheExactFilters()
    {
        var (client, handler) = Make(_ => (HttpStatusCode.OK, Page("[" + Issue(50, 15) + "]")));

        var byId = await client.FindIssuesByComicVineIdAsync(686521, CancellationToken.None);
        var byUpc = await client.FindIssuesByUpcAsync(" 75960609558200111 ", CancellationToken.None);

        Assert.Equal(new ComicIssueHit(50, 15), Assert.Single(byId));
        Assert.Equal(new ComicIssueHit(50, 15), Assert.Single(byUpc));
        Assert.EndsWith("/issue/?cv_id=686521", handler.Requests[0].RequestUri!.OriginalString);
        Assert.EndsWith("/issue/?upc=75960609558200111", handler.Requests[1].RequestUri!.OriginalString);
    }

    [Fact]
    public async Task VolumeIssues_CarryMetronsCoverHash()
    {
        var (client, _) = Make(_ => (HttpStatusCode.OK, Page("[" + Issue(50, 15) + "]")));

        var issue = Assert.Single(await client.GetVolumeIssuesAsync(15, CancellationToken.None));

        Assert.Equal("c585eb18bf1e5423", issue.CoverHash);
    }

}

public class ComicProviderFactoryTests : Acquisition.AcquisitionTestBase
{
    [Fact]
    public void ProvidersAreBuiltFromTheSavedCredentials_AndSayWhatIsMissing()
    {
        Assert.Null(ComicProviderFactory.Create(Context, ComicProvider.ComicVine));
        Assert.Null(ComicProviderFactory.Create(Context, ComicProvider.Metron));
        Assert.Contains("Metron API token", ComicProviderFactory.MissingCredentialsMessage(ComicProvider.Metron));
        Assert.Contains("ComicVine API key", ComicProviderFactory.MissingCredentialsMessage(ComicProvider.ComicVine));

        Paperbunkr.Data.Credentials.CredentialStore.Set(Context, "ComicVine", CredentialKind.ApiKey, "KEY");
        Paperbunkr.Data.Credentials.CredentialStore.Set(Context, "Metron", CredentialKind.Username, "reader");
        Assert.Null(ComicProviderFactory.Create(Context, ComicProvider.Metron));
        Paperbunkr.Data.Credentials.CredentialStore.Set(Context, "Metron", CredentialKind.Password, "pw");

        Assert.Equal(ComicProvider.ComicVine, ComicProviderFactory.Create(Context, ComicProvider.ComicVine)!.Kind);
        Assert.Equal(ComicProvider.Metron, ComicProviderFactory.Create(Context, ComicProvider.Metron)!.Kind);
    }

    [Theory]
    [InlineData("Metron", ComicProvider.Metron)]
    [InlineData(" metron ", ComicProvider.Metron)]
    [InlineData("ComicVine", ComicProvider.ComicVine)]
    [InlineData("", ComicProvider.ComicVine)]
    [InlineData(null, ComicProvider.ComicVine)]
    public void Parse_DefaultsToComicVine(string? text, ComicProvider expected) => Assert.Equal(expected, ComicProviderFactory.Parse(text));
}

[Collection("MetronQuota")]
public class MetronQuotaTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    public MetronQuotaTests()
    {
        MetronQuota.Reset();
        MetronQuota.Clock = () => Now;
    }

    public void Dispose()
    {
        MetronQuota.Reset();
        MetronQuota.Clock = () => DateTimeOffset.UtcNow;
    }

    private sealed class HeaderHandler(int remaining, int limit = 5000, long? reset = null) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"count":0,"next":null,"results":[]}""") };
            response.Headers.Add("X-RateLimit-Sustained-Limit", limit.ToString());
            response.Headers.Add("X-RateLimit-Sustained-Remaining", remaining.ToString());
            response.Headers.Add("X-RateLimit-Sustained-Reset", (reset ?? Now.AddHours(5).ToUnixTimeSeconds()).ToString());
            return Task.FromResult(response);
        }
    }

    private static MetronClient Client(HttpMessageHandler handler, ComicVineRequestPriority priority) => new("u", "p", priority, new HttpClient(handler));

    [Fact]
    public async Task BackgroundRequests_StopOnceTheDaysQuotaIsDownToTheReserve_ButInteractiveOnesStillGo()
    {
        var handler = new HeaderHandler(remaining: 400, limit: 5000);
        var background = Client(handler, ComicVineRequestPriority.Low);
        var interactive = Client(handler, ComicVineRequestPriority.High);

        await interactive.GetVolumeIssuesAsync(1, CancellationToken.None);
        Assert.True(MetronQuota.BackgroundShouldWait(out var wait));
        Assert.Equal(TimeSpan.FromHours(5), wait);

        int before = handler.Requests;
        var ex = await Assert.ThrowsAsync<ComicVineException>(() => background.GetVolumeIssuesAsync(1, CancellationToken.None));
        Assert.Equal(107, ex.ApiStatusCode);
        Assert.Contains("daily limit", ex.Message);
        Assert.Equal(before, handler.Requests);

        await interactive.GetVolumeIssuesAsync(2, CancellationToken.None);
        Assert.Equal(before + 1, handler.Requests);
    }

    [Fact]
    public async Task PlentyOfQuota_OrAResetWindowThatHasPassed_DoesNotBlockBackgroundWork()
    {
        var plenty = new HeaderHandler(remaining: 4000);
        await Client(plenty, ComicVineRequestPriority.Low).GetVolumeIssuesAsync(1, CancellationToken.None);
        Assert.False(MetronQuota.BackgroundShouldWait(out _));

        MetronQuota.Reset();
        var low = new HeaderHandler(remaining: 3, reset: Now.AddHours(-1).ToUnixTimeSeconds());
        await Client(low, ComicVineRequestPriority.High).GetVolumeIssuesAsync(1, CancellationToken.None);
        Assert.False(MetronQuota.BackgroundShouldWait(out _));

        MetronQuota.Reset();
        Assert.False(MetronQuota.BackgroundShouldWait(out _));
    }

    [Fact]
    public async Task TheReserveScalesWithTheAccountsLimit_ASupporterWithAHugeLimitKeepsMoreInHand()
    {
        var handler = new HeaderHandler(remaining: 900, limit: 20000);
        await Client(handler, ComicVineRequestPriority.High).GetVolumeIssuesAsync(1, CancellationToken.None);
        Assert.True(MetronQuota.BackgroundShouldWait(out _));

        MetronQuota.Reset();
        var small = new HeaderHandler(remaining: 60, limit: 200);
        await Client(small, ComicVineRequestPriority.High).GetVolumeIssuesAsync(1, CancellationToken.None);
        Assert.False(MetronQuota.BackgroundShouldWait(out _));
    }
}
