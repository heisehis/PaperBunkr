using System.Globalization;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed record SeriesPlacement(Series Target, bool Moved, bool OwnsSeries, string? PreviousSeriesName);

public static class SeriesSplit
{
    public const string KeepTogetherKey = "KeepTogether";

    public static bool KeepsTogether(Series series) => MangaFieldLocks.IsLocked(series, KeepTogetherKey);

    public static void SetKeepTogether(Series series, bool keep)
    {
        var locks = MangaFieldLocks.Parse(series.LockedFields);
        if (keep)
        {
            locks.Add(KeepTogetherKey);
        }
        else
        {
            locks.Remove(KeepTogetherKey);
        }

        series.LockedFields = MangaFieldLocks.Join(locks);
    }

    public static string? LinkOf(PaperbunkrDbContext context, int seriesId, ComicProvider provider) =>
        context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.EntityId == seriesId && e.Provider == provider)
            .Select(e => e.ExternalId)
            .FirstOrDefault();

    public static SeriesPlacement Resolve(PaperbunkrDbContext context, Issue tracked, ComicProvider provider, ComicVineVolumeSearchResult volume)
    {
        var series = tracked.Series;
        if (series is null)
        {
            throw new InvalidOperationException("The issue's series must be loaded.");
        }

        string wanted = volume.Id.ToString(CultureInfo.InvariantCulture);
        string? link = series.Id == 0 ? null : LinkOf(context, series.Id, provider);
        if (link == wanted)
        {
            return new SeriesPlacement(series, false, true, null);
        }

        int comics = series.Id == 0 ? 1 : context.Issues.Count(i => i.SeriesId == series.Id);
        Series? linked = FindLinked(context, provider, wanted, series.Id);

        bool mismatch = link is not null || (comics > 1 && !ComicFormatHints.SameTitle(series.Name, volume.Name));
        if (KeepsTogether(series))
        {
            return new SeriesPlacement(series, false, link is null, null);
        }

        if (!mismatch || comics <= 1)
        {
            return comics <= 1 && linked is not null
                ? Move(tracked, series, linked)
                : new SeriesPlacement(series, false, true, null);
        }

        Series? target = linked;
        string lowered = volume.Name.Trim().ToLowerInvariant();
        target ??= context.Series
            .Where(s => s.Id != series.Id && s.RemoteSourceId == null && s.Name.ToLower() == lowered)
            .AsEnumerable()
            .FirstOrDefault(s => LinkOf(context, s.Id, provider) is null);

        if (target is null)
        {
            bool nameTaken = context.Series.Any(s => s.Id != series.Id && s.Name.ToLower() == lowered);
            target = new Series
            {
                Name = nameTaken && !string.IsNullOrWhiteSpace(volume.StartYear) ? $"{volume.Name.Trim()} ({volume.StartYear})" : volume.Name.Trim(),
                ContentType = series.ContentType,
                ContentTypeSource = series.ContentTypeSource,
                ContentTypeLocked = series.ContentTypeLocked,
                ReadingMode = series.ReadingMode,
                PageLayoutMode = series.PageLayoutMode,
                PageFitModeOverride = series.PageFitModeOverride,
                AutoRotateOverride = series.AutoRotateOverride,
                ReaderProfileId = series.ReaderProfileId,
                EmbeddedSyncEnabled = series.EmbeddedSyncEnabled,
            };
            context.Series.Add(target);
        }

        return Move(tracked, series, target);
    }

    private static Series? FindLinked(PaperbunkrDbContext context, ComicProvider provider, string externalId, int exceptSeriesId)
    {
        int id = context.ComicMetadataExternalIds
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series && e.Provider == provider && e.ExternalId == externalId && e.EntityId != exceptSeriesId)
            .Select(e => e.EntityId)
            .FirstOrDefault();
        return id == 0 ? null : context.Series.Find(id);
    }

    private static SeriesPlacement Move(Issue tracked, Series from, Series to)
    {
        tracked.Series = to;
        if (to.Id != 0)
        {
            tracked.SeriesId = to.Id;
        }

        return new SeriesPlacement(to, true, true, from.Name);
    }

    public static string? NameBeforeScrape(Series series) =>
        series.Titles.FirstOrDefault(t => t.Type == SeriesTitleType.BeforeScrape)?.Value;

    public static void RememberNameBeforeRename(Series series)
    {
        if (series.Titles.All(t => t.Type != SeriesTitleType.BeforeScrape))
        {
            series.Titles.Add(new SeriesTitle { Value = series.Name, Type = SeriesTitleType.BeforeScrape });
        }
    }
}
