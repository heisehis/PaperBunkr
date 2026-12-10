using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public sealed class LibraryMatcher
{
    private readonly PaperbunkrDbContext _context;
    private Dictionary<(ComicProvider, string), int>? _issueByExternal;
    private Dictionary<(ComicProvider, string), int>? _seriesByExternal;
    private Dictionary<int, (string Name, int? Year)>? _series;
    private Dictionary<string, List<KeyValuePair<int, (string Name, int? Year)>>>? _seriesByNameKey;
    private Dictionary<int, List<(int Id, string? Number)>>? _ownedBySeries;
    private HashSet<int>? _ownedIds;

    public LibraryMatcher(PaperbunkrDbContext context) => _context = context;

    public int? OwnedIssueByExternalId(ComicProvider provider, int externalIssueId)
    {
        LoadOwned();
        _issueByExternal ??= _context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Issue)
            .Select(e => new { e.Provider, e.ExternalId, e.EntityId })
            .AsEnumerable()
            .GroupBy(e => (e.Provider, e.ExternalId.Trim()))
            .ToDictionary(g => g.Key, g => g.First().EntityId);

        return _issueByExternal.TryGetValue((provider, externalIssueId.ToString(CultureInfo.InvariantCulture)), out int id) && _ownedIds!.Contains(id) ? id : null;
    }

    public int? ResolveSeries(ComicProvider provider, int externalSeriesId, string name, int? startYear, int? knownLocalSeriesId)
    {
        LoadSeries();
        if (knownLocalSeriesId is int known && _series!.ContainsKey(known))
        {
            return known;
        }

        _seriesByExternal ??= _context.ComicMetadataExternalIds.AsNoTracking()
            .Where(e => e.EntityKind == ComicMetadataEntityKind.Series)
            .Select(e => new { e.Provider, e.ExternalId, e.EntityId })
            .AsEnumerable()
            .GroupBy(e => (e.Provider, e.ExternalId.Trim()))
            .ToDictionary(g => g.Key, g => g.First().EntityId);

        if (BySeriesId(provider, externalSeriesId) is int direct)
        {
            return direct;
        }

        if (provider == ComicProvider.Metron
            && _context.ReleaseSeries.AsNoTracking().Where(m => m.Provider == ComicProvider.Metron && m.SeriesId == externalSeriesId)
                .Select(m => m.ComicVineId).FirstOrDefault() is int comicVineId
            && BySeriesId(ComicProvider.ComicVine, comicVineId) is int viaComicVine)
        {
            return viaComicVine;
        }

        if (provider == ComicProvider.ComicVine)
        {
            foreach (int metronId in _context.ReleaseSeries.AsNoTracking()
                         .Where(m => m.Provider == ComicProvider.Metron && m.ComicVineId == externalSeriesId).Select(m => m.SeriesId).ToList())
            {
                if (BySeriesId(ComicProvider.Metron, metronId) is int viaMetron)
                {
                    return viaMetron;
                }
            }
        }

        string key = SeriesNames.Key(name);
        if (key.Length == 0)
        {
            return null;
        }

        _seriesByNameKey ??= _series!.GroupBy(s => SeriesNames.Key(s.Value.Name)).ToDictionary(g => g.Key, g => g.ToList());
        var byName = _seriesByNameKey.TryGetValue(key, out var sameName) ? sameName.ToList() : new List<KeyValuePair<int, (string Name, int? Year)>>();
        if (startYear is int year)
        {
            byName = byName.Where(s => s.Value.Year is null || Math.Abs(s.Value.Year.Value - year) <= 1).ToList();
        }

        return byName.Count == 1 ? byName[0].Key : null;
    }

    private readonly Dictionary<(ComicProvider, int), int?> _releaseSeries = new();

    public bool OwnsRelease(PullListRelease release, int? yearBegan, int? knownLocalSeriesId)
    {
        if (OwnedIssueByExternalId(release.Provider, release.ExternalIssueId) is not null)
        {
            return true;
        }

        var key = (release.Provider, release.SeriesId);
        if (!_releaseSeries.TryGetValue(key, out int? local))
        {
            local = ResolveSeries(release.Provider, release.SeriesId, release.SeriesName, yearBegan, knownLocalSeriesId);
            _releaseSeries[key] = local;
        }

        return local is int seriesId && OwnedIssueInSeries(seriesId, release.IssueNumber) is not null;
    }

    public int? OwnedIssueInSeries(int localSeriesId, string? number)
    {
        LoadOwned();
        return _ownedBySeries!.TryGetValue(localSeriesId, out var issues)
            ? issues.Where(i => IssueNumbers.Equal(i.Number, number)).Select(i => (int?)i.Id).FirstOrDefault()
            : null;
    }

    private int? BySeriesId(ComicProvider provider, int id) =>
        _seriesByExternal!.TryGetValue((provider, id.ToString(CultureInfo.InvariantCulture)), out int local) && _series!.ContainsKey(local) ? local : null;

    private void LoadSeries()
    {
        if (_series is not null)
        {
            return;
        }

        var years = _context.Issues.AsNoTracking().Where(i => i.Year != null && i.Year > 0)
            .GroupBy(i => i.SeriesId).Select(g => new { SeriesId = g.Key, Year = g.Min(i => i.Year) }).ToList()
            .ToDictionary(x => x.SeriesId, x => x.Year);
        _series = _context.Series.AsNoTracking().Select(s => new { s.Id, s.Name }).ToList()
            .ToDictionary(s => s.Id, s => (s.Name, years.GetValueOrDefault(s.Id)));
    }

    private void LoadOwned()
    {
        if (_ownedBySeries is not null)
        {
            return;
        }

        var owned = _context.Issues.AsNoTracking().Where(i => !i.IsPlaceholder && !i.FileIsMissing)
            .Select(i => new { i.Id, i.SeriesId, i.Number }).ToList();
        _ownedIds = owned.Select(i => i.Id).ToHashSet();
        _ownedBySeries = owned.GroupBy(i => i.SeriesId).ToDictionary(g => g.Key, g => g.Select(i => (i.Id, i.Number)).ToList());
    }
}
