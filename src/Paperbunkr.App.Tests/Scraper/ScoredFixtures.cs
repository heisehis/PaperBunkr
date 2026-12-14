using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Tests;

internal static class ScoredFixtures
{
    public static ScoredVolume Scored(ComicVineVolumeSearchResult volume, double score, params ScoreReason[] reasons) =>
        new(volume, new MatchScore(score, reasons));

    public static RankedSearch Ranked(params (ComicVineVolumeSearchResult Volume, double Score)[] items) =>
        new(items.Select(i => Scored(i.Volume, i.Score)).ToList(), "Batman #1", null);
}
