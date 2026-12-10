using Paperbunkr.Data.Acquisition;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Tests.Acquisition;

public class OwnedWantedDetectionTests : AcquisitionTestBase
{
    private Series LocalSeries(string name, params (string Number, int? Year, bool Placeholder, bool Missing)[] issues)
    {
        var series = new Series { Name = name };
        Context.Series.Add(series);
        Context.SaveChanges();
        foreach (var (number, year, placeholder, missing) in issues)
        {
            Context.Issues.Add(new Issue { SeriesId = series.Id, Number = number, Year = year, IsPlaceholder = placeholder, FileIsMissing = missing });
        }

        Context.SaveChanges();
        return series;
    }

    private WantedIssue Want(WatchedSeries watched, int externalIssueId, string number, WantedIssueStatus status = WantedIssueStatus.Wanted)
    {
        var wanted = new WantedIssue { WatchedSeriesId = watched.Id, Provider = watched.Provider, ExternalIssueId = externalIssueId, IssueNumber = number, Status = status, CreatedAt = DateTime.UtcNow };
        Context.WantedIssues.Add(wanted);
        Context.SaveChanges();
        return wanted;
    }

    private void ExternalId(ComicMetadataEntityKind kind, int entityId, ComicProvider provider, int externalId)
    {
        Context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId { EntityKind = kind, EntityId = entityId, Provider = provider, ExternalId = externalId.ToString() });
        Context.SaveChanges();
    }

    private WatchedSeries Track(int volumeId, string name, ComicProvider provider = ComicProvider.Metron) =>
        WantedService.TrackVolume(Context, Volume(volumeId, name), seriesId: null, watchFutureReleases: true, provider);

    [Fact]
    public void AScrapedFile_WithTheWantedIssuesId_CountsAsAcquired_WithoutASeriesLink()
    {
        var watched = Track(10, "Absolute Batman");
        var wanted = Want(watched, 5001, "12");
        var series = LocalSeries("Absolute Batman (2024)", ("12", 2025, false, false));
        ExternalId(ComicMetadataEntityKind.Issue, Context.Issues.Single().Id, ComicProvider.Metron, 5001);

        var result = WantedService.CloseOwnedDetailed(Context);

        Assert.Single(result.Closed);
        Assert.Equal(WantedIssueStatus.Imported, wanted.Status);
        Assert.Equal(Context.Issues.Single().Id, wanted.IssueId);
        Assert.NotNull(wanted.ImportedAt);
        Assert.NotEqual(0, series.Id);
    }

    [Fact]
    public void ASeriesCarryingTheTrackedSeriesId_IsLinked_AndTheNumberMatches()
    {
        var watched = Track(10, "Spawn");
        var wanted = Want(watched, 1, "350");
        var series = LocalSeries("Spawn (Renamed)", ("350", 2024, false, false));
        ExternalId(ComicMetadataEntityKind.Series, series.Id, ComicProvider.Metron, 10);

        WantedService.CloseOwnedDetailed(Context);

        Assert.Equal(WantedIssueStatus.Imported, wanted.Status);
        Assert.Equal(series.Id, Context.WatchedSeries.Single().SeriesId);
    }

    [Fact]
    public void AMetronFollow_MatchesASeriesScrapedFromComicVine_ThroughMetronsComicVineId()
    {
        var watched = Track(10, "Saga");
        var wanted = Want(watched, 1, "72");
        Context.ReleaseSeries.Add(new ReleaseSeriesInfo { SeriesId = 10, Name = "Saga", ComicVineId = 4321, FetchedAt = DateTime.UtcNow });
        Context.SaveChanges();
        var series = LocalSeries("Saga Deluxe", ("72", 2024, false, false));
        ExternalId(ComicMetadataEntityKind.Series, series.Id, ComicProvider.ComicVine, 4321);

        WantedService.CloseOwnedDetailed(Context);

        Assert.Equal(WantedIssueStatus.Imported, wanted.Status);
    }

    [Fact]
    public void TheNameFallback_NeedsExactlyOneSeriesOfThatName()
    {
        var unique = Want(Track(10, "Hellboy"), 1, "3");
        LocalSeries("Hellboy", ("3", 2016, false, false));
        var ambiguous = Want(Track(20, "Batman"), 2, "160");
        LocalSeries("Batman", ("160", 2016, false, false));
        LocalSeries("Batman", ("160", 2017, false, false));
        var olderVolume = Want(Track(30, "Spawn"), 3, "5");
        LocalSeries("Spawn", ("5", 2016, false, false));
        LocalSeries("Spawn", ("5", 1992, false, false));

        WantedService.CloseOwnedDetailed(Context);

        Assert.Equal(WantedIssueStatus.Imported, unique.Status);
        Assert.Equal(WantedIssueStatus.Wanted, ambiguous.Status);
        Assert.Equal(WantedIssueStatus.Imported, olderVolume.Status);
    }

    [Fact]
    public void PlaceholdersAndMissingFiles_DoNotCount_ButAnIHaveThisIssueDoes()
    {
        var watched = Track(10, "Spawn");
        var placeholder = Want(watched, 1, "351");
        var missing = Want(watched, 2, "352");
        var ignored = Want(watched, 3, "353", WantedIssueStatus.Ignored);
        LocalSeries("Spawn", ("351", null, true, false), ("352", null, false, true), ("353", null, false, false));

        var result = WantedService.CloseOwnedDetailed(Context);

        Assert.Equal(new[] { ignored.Id }, result.Closed.Select(w => w.Id));
        Assert.Equal(WantedIssueStatus.Wanted, placeholder.Status);
        Assert.Equal(WantedIssueStatus.Wanted, missing.Status);
        Assert.Equal(WantedIssueStatus.Imported, ignored.Status);
    }

    [Fact]
    public void AReleaseOnTheShelf_CountsAsOwned_ByIssueIdOrBySeriesAndNumber()
    {
        var series = LocalSeries("Absolute Flash", ("1", 2025, false, false));
        ExternalId(ComicMetadataEntityKind.Issue, Context.Issues.Single().Id, ComicProvider.Metron, 9001);
        var byId = new PullListRelease { ExternalIssueId = 9001, SeriesId = 77, SeriesName = "Something Else", IssueNumber = "1" };
        var byName = new PullListRelease { ExternalIssueId = 9002, SeriesId = 78, SeriesName = "Absolute Flash", IssueNumber = "1" };
        var notOwned = new PullListRelease { ExternalIssueId = 9003, SeriesId = 78, SeriesName = "Absolute Flash", IssueNumber = "2" };
        var matcher = new LibraryMatcher(Context);

        Assert.True(matcher.OwnsRelease(byId, null, null));
        Assert.True(matcher.OwnsRelease(byName, 2025, null));
        Assert.False(matcher.OwnsRelease(notOwned, 2025, null));
        Assert.NotEqual(0, series.Id);
    }
}
