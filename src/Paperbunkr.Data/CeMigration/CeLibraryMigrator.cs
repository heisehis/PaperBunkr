using System.Xml.Linq;
using cYo.Common.Xml;
using cYo.Projects.ComicRack.Engine;
using cYo.Projects.ComicRack.Engine.Database;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.SmartLists.CeImport;

namespace Paperbunkr.Data.CeMigration;

public class CeLibraryMigrator
{
    private readonly Func<string, ComicInfo?> _embeddedInfoReader;

    public CeLibraryMigrator()
        : this(EmbeddedComicInfoReader.TryRead)
    {
    }

    internal CeLibraryMigrator(Func<string, ComicInfo?> embeddedInfoReader)
    {
        _embeddedInfoReader = embeddedInfoReader;
    }

    public static ComicDatabase LoadFromXml(string comicDbXmlPath, Action<int>? progress = null)
    {
        return ComicDatabase.LoadXml(comicDbXmlPath, StripComicListsAndDeserialize, progress);
    }

    public static CeLibraryLoadResult LoadFromXmlWithSmartLists(string comicDbXmlPath, Action<int>? progress = null)
    {
        IReadOnlyList<CeSmartListDraft> lists = Array.Empty<CeSmartListDraft>();
        ComicDatabase database = ComicDatabase.LoadXml(comicDbXmlPath, source =>
        {
            var document = XDocument.Load(source);
            lists = CeComicDbSmartListReader.Read(document);
            document.Root?.Element("ComicLists")?.Remove();
            using var stripped = new MemoryStream();
            document.Save(stripped);
            stripped.Position = 0;
            return XmlUtility.Load<ComicDatabase>(stripped, compressed: false);
        }, progress);
        return new CeLibraryLoadResult(database, lists);
    }

    private static ComicDatabase StripComicListsAndDeserialize(Stream source)
    {
        var document = XDocument.Load(source);
        document.Root?.Element("ComicLists")?.Remove();

        using var strippedXml = new MemoryStream();
        document.Save(strippedXml);
        strippedXml.Position = 0;
        return XmlUtility.Load<ComicDatabase>(strippedXml, compressed: false);
    }

    public MigrationPreview Preview(ComicDatabase database, PaperbunkrDbContext context, IReadOnlyList<CeSmartListDraft>? smartLists = null)
    {
        var seriesNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int guessedContentType = 0;
        int issueCount = 0;
        var effectiveInfoCache = new Dictionary<ComicBook, ComicInfo?>();

        foreach (var group in GroupBySeries(database, effectiveInfoCache))
        {
            seriesNames.Add(group.Key);
            issueCount += group.Count();
            if (group.Any(b => b.Manga == MangaYesNo.Unknown))
            {
                guessedContentType++;
            }
        }

        var distinctNames = seriesNames.ToList();
        var existingNames = context.Series.Select(s => s.Name).ToList();

        var conflicts = SeriesNameMatcher.FindIntraGroupCandidates(distinctNames)
            .Concat(SeriesNameMatcher.FindAgainstExistingCandidates(distinctNames, existingNames))
            .ToList();

        smartLists ??= Array.Empty<CeSmartListDraft>();
        var existingListNames = context.SmartLists.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var smartListRows = new List<CeSmartListPreviewRow>();
        foreach (CeSmartListDraft draft in smartLists)
        {
            string name = draft.IsEmpty ? draft.Name : UniqueName(draft.Name, existingListNames);
            if (!draft.IsEmpty) existingListNames.Add(name);
            smartListRows.Add(new CeSmartListPreviewRow(draft.Name, name, !draft.IsEmpty, draft.Warnings,
                draft.IsEmpty ? $"'{draft.Name}' was not imported: none of its conditions can be used here, and an empty list would match the whole library." : null));
        }
        return new MigrationPreview(seriesNames.Count, issueCount, guessedContentType, conflicts, smartListRows);
    }

    public MigrationResult Migrate(ComicDatabase database, PaperbunkrDbContext context, MigrationOptions? options = null, IReadOnlyList<CeSmartListDraft>? smartLists = null)
    {
        options ??= new MigrationOptions();

        int seriesCreated = 0;
        int seriesMerged = 0;
        int issuesCreated = 0;
        int guessedContentType = 0;
        int smartListsCreated = 0;
        int smartListsRejected = 0;
        var smartListWarnings = new List<string>();

        var effectiveInfoCache = new Dictionary<ComicBook, ComicInfo?>();
        var rawGroups = GroupBySeries(database, effectiveInfoCache).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var rawNames = rawGroups.Keys.ToList();

        var canonicalOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in options.MergeGroups)
        {
            var namesInGroup = group.Where(n => rawGroups.ContainsKey(n)).ToList();
            if (namesInGroup.Count == 0)
            {
                continue;
            }

            string canonical = namesInGroup[0];
            foreach (string name in namesInGroup)
            {
                canonicalOf[name] = canonical;
            }
        }

        var effectiveBooks = new Dictionary<string, List<ComicBook>>(StringComparer.OrdinalIgnoreCase);
        var effectiveMembers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in rawNames)
        {
            string canonical = canonicalOf.TryGetValue(name, out string? c) ? c : name;
            if (!effectiveBooks.TryGetValue(canonical, out var books))
            {
                books = new List<ComicBook>();
                effectiveBooks[canonical] = books;
                effectiveMembers[canonical] = new List<string>();
            }

            books.AddRange(rawGroups[name]);
            effectiveMembers[canonical].Add(name);
        }

        var existingSeriesByName = context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals)
            .AsEnumerable()
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var existingNamesBeforeMigration = existingSeriesByName.Keys.ToList();

        var rawNameToSeries = new Dictionary<string, Series>(StringComparer.OrdinalIgnoreCase);

        foreach (var (canonicalName, books) in effectiveBooks)
        {
            Series? target = null;
            foreach (string memberName in effectiveMembers[canonicalName])
            {
                if (options.MergeIntoExisting.TryGetValue(memberName, out int existingId))
                {
                    target = existingSeriesByName.Values.FirstOrDefault(s => s.Id == existingId)
                        ?? context.Series.Include(s => s.Issues).ThenInclude(i => i.MetadataProposals).First(s => s.Id == existingId);
                    break;
                }
            }

            bool isExplicitMerge = target is not null;

            if (target is null && existingSeriesByName.TryGetValue(canonicalName, out var exact))
            {
                target = exact;
            }

            if (target is not null)
            {
                var existingKeys = new HashSet<(string?, string?)>(target.Issues.Select(i => (i.EffectiveNumber(), i.EffectiveVolume())));
                int added = 0;
                foreach (var book in books)
                {
                    var issue = MapIssue(book, effectiveInfoCache);
                    if (!existingKeys.Add((issue.EffectiveNumber(), issue.EffectiveVolume())))
                    {
                        continue;
                    }

                    issue.Series = target;
                    target.Issues.Add(issue);
                    context.Issues.Add(issue);
                    issuesCreated++;
                    added++;
                }

                if (isExplicitMerge || added > 0)
                {
                    seriesMerged++;
                }

                foreach (string memberName in effectiveMembers[canonicalName])
                {
                    rawNameToSeries[memberName] = target;
                }

                continue;
            }

            var series = new Series { Name = canonicalName, SortName = canonicalName };

            series.Publisher = books.Select(b => b.Publisher).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            series.Genre = books.Select(b => b.Genre).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            series.Summary = books.Select(b => b.Summary).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            series.Status = books.Any(b => b.SeriesComplete == YesNo.Yes) ? SeriesStatus.Completed : SeriesStatus.Unknown;

            var (contentType, readingMode) = MapMangaField(books[0].Manga);
            series.ContentType = contentType;
            series.ReadingMode = readingMode;
            series.ContentTypeSource = contentType == ContentType.Unknown ? ContentTypeSource.Unset : ContentTypeSource.Embedded;

            if (books.Any(b => b.Manga == MangaYesNo.Unknown))
            {
                guessedContentType++;
            }

            context.Series.Add(series);
            seriesCreated++;

            foreach (var book in books)
            {
                var issue = MapIssue(book, effectiveInfoCache);
                issue.Series = series;
                series.Issues.Add(issue);
                context.Issues.Add(issue);
                issuesCreated++;
            }

            foreach (string memberName in effectiveMembers[canonicalName])
            {
                rawNameToSeries[memberName] = series;
            }
        }

        int conflictsPending = WriteConflictRows(context, rawNames, existingSeriesByName, existingNamesBeforeMigration, canonicalOf, rawNameToSeries, options);

        var takenListNames = context.SmartLists.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (CeSmartListDraft draft in smartLists ?? Array.Empty<CeSmartListDraft>())
        {
            if (draft.IsEmpty)
            {
                smartListsRejected++;
                smartListWarnings.Add($"'{draft.Name}' was not imported: none of its conditions can be used here, and an empty list would match the whole library.");
                continue;
            }
            SmartList imported = draft.List;
            imported.Name = UniqueName(draft.Name, takenListNames);
            takenListNames.Add(imported.Name);
            imported.SortOrder = context.SmartLists.Count() + smartListsCreated;
            context.SmartLists.Add(imported);
            smartListsCreated++;
            smartListWarnings.AddRange(draft.Warnings.Select(w => w with { ListName = imported.Name }).Select(w => w.ToString()));
        }

        context.SaveChanges();
        return new MigrationResult(seriesCreated, issuesCreated, guessedContentType, seriesMerged, conflictsPending, smartListsCreated, smartListsRejected, smartListWarnings);
    }

    private static string UniqueName(string name, HashSet<string> taken)
    {
        if (!taken.Contains(name)) return name;
        for (int n = 2; ; n++)
        {
            string candidate = $"{name} ({n})";
            if (!taken.Contains(candidate)) return candidate;
        }
    }

    private static int WriteConflictRows(
        PaperbunkrDbContext context,
        List<string> rawNames,
        Dictionary<string, Series> existingSeriesByName,
        List<string> existingNamesBeforeMigration,
        Dictionary<string, string> canonicalOf,
        Dictionary<string, Series> rawNameToSeries,
        MigrationOptions options)
    {
        int pendingCount = 0;

        foreach (var candidate in SeriesNameMatcher.FindIntraGroupCandidates(rawNames))
        {
            string canonicalA = canonicalOf.TryGetValue(candidate.IncomingName, out string? ca) ? ca : candidate.IncomingName;
            string canonicalB = canonicalOf.TryGetValue(candidate.MatchedName, out string? cb) ? cb : candidate.MatchedName;
            if (string.Equals(canonicalA, canonicalB, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool keptSeparate = options.ResolvedKeepSeparate.Contains(candidate);
            context.SeriesConflicts.Add(new SeriesConflict
            {
                IncomingName = candidate.IncomingName,
                MatchedName = candidate.MatchedName,
                Similarity = candidate.Similarity,
                Status = keptSeparate ? SeriesConflictStatus.KeptSeparate : SeriesConflictStatus.Pending,
                SeriesA = rawNameToSeries.GetValueOrDefault(candidate.IncomingName),
                SeriesB = rawNameToSeries.GetValueOrDefault(candidate.MatchedName),
            });

            if (!keptSeparate)
            {
                pendingCount++;
            }
        }

        foreach (var candidate in SeriesNameMatcher.FindAgainstExistingCandidates(rawNames, existingNamesBeforeMigration))
        {
            if (rawNameToSeries.TryGetValue(candidate.IncomingName, out var target)
                && string.Equals(target.Name, candidate.MatchedName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool keptSeparate = options.ResolvedKeepSeparate.Contains(candidate);
            context.SeriesConflicts.Add(new SeriesConflict
            {
                IncomingName = candidate.IncomingName,
                MatchedName = candidate.MatchedName,
                Similarity = candidate.Similarity,
                Status = keptSeparate ? SeriesConflictStatus.KeptSeparate : SeriesConflictStatus.Pending,
                SeriesA = rawNameToSeries.GetValueOrDefault(candidate.IncomingName),
                ExistingSeries = existingSeriesByName.GetValueOrDefault(candidate.MatchedName),
            });

            if (!keptSeparate)
            {
                pendingCount++;
            }
        }

        return pendingCount;
    }

    private IEnumerable<IGrouping<string, ComicBook>> GroupBySeries(ComicDatabase database, Dictionary<ComicBook, ComicInfo?> effectiveInfoCache)
    {
        return database.Books
            .Where(b => b != null)
            .GroupBy(b => EffectiveSeriesName(b, effectiveInfoCache), StringComparer.OrdinalIgnoreCase);
    }

    private string EffectiveSeriesName(ComicBook book, Dictionary<ComicBook, ComicInfo?> effectiveInfoCache)
    {
        var embedded = ResolveEmbeddedInfo(book, effectiveInfoCache);
        string? series = !string.IsNullOrWhiteSpace(embedded?.Series) ? embedded!.Series : book.Series;
        return string.IsNullOrWhiteSpace(series) ? "Unknown" : series.Trim();
    }

    private ComicInfo? ResolveEmbeddedInfo(ComicBook book, Dictionary<ComicBook, ComicInfo?> effectiveInfoCache)
    {
        if (effectiveInfoCache.TryGetValue(book, out var cached))
        {
            return cached;
        }

        ComicInfo? embedded = !string.IsNullOrWhiteSpace(book.FilePath)
            ? _embeddedInfoReader(book.FilePath)
            : null;
        effectiveInfoCache[book] = embedded;
        return embedded;
    }

    public static (ContentType ContentType, ReadingMode ReadingMode) MapMangaField(MangaYesNo manga) => manga switch
    {
        MangaYesNo.YesAndRightToLeft => (ContentType.Manga, ReadingMode.RightToLeft),
        MangaYesNo.Yes => (ContentType.Manga, ReadingMode.LeftToRight),
        MangaYesNo.No => (ContentType.Comic, ReadingMode.LeftToRight),
        _ => (ContentType.Unknown, ReadingMode.LeftToRight),
    };

    public static PageSpreadPosition MapSpreadPosition(ComicPagePosition position) => position switch
    {
        ComicPagePosition.Near => PageSpreadPosition.Near,
        ComicPagePosition.Far => PageSpreadPosition.Far,
        _ => PageSpreadPosition.Default,
    };

    private Issue MapIssue(ComicBook book, Dictionary<ComicBook, ComicInfo?> effectiveInfoCache)
    {
        var issue = new Issue();
        MapStoryFields(book, issue);

        var embedded = ResolveEmbeddedInfo(book, effectiveInfoCache);
        if (embedded is not null)
        {
            MapStoryFields(embedded, issue, preferIncomingWhenPresent: true);
        }

        issue.FilePath = NullIfEmpty(book.FilePath);
        issue.AddedTime = book.AddedTime != DateTime.MinValue ? book.AddedTime : null;
        issue.ReleasedTime = book.ReleasedTime != DateTime.MinValue ? book.ReleasedTime : null;
        issue.OpenedTime = book.OpenedTime != DateTime.MinValue ? book.OpenedTime : null;
        issue.LastPageRead = book.LastPageRead;
        issue.FileIsMissing = book.FileIsMissing;
        issue.FileSize = book.FileSize > 0 ? book.FileSize : null;
        issue.FileModifiedTime = book.FileModifiedTime != DateTime.MinValue ? book.FileModifiedTime : null;
        issue.FileCreationTime = book.FileCreationTime != DateTime.MinValue ? book.FileCreationTime : null;
        Paperbunkr.Data.Library.IssueFileStats.TryApply(issue);
        issue.CustomThumbnailKey = NullIfEmpty(book.CustomThumbnailKey);

        issue.IsFinalIssue = book.SeriesComplete == YesNo.Yes;

        return issue;
    }

    public static void MapStoryFields(ComicInfo info, Issue issue, bool onlyIfBlank = false, bool preferIncomingWhenPresent = false)
    {
        T Pick<T>(T current, T incoming)
        {
            if (preferIncomingWhenPresent)
            {
                return incoming is not null ? incoming : current;
            }

            return onlyIfBlank && current is not null ? current : incoming;
        }

        issue.Title = Pick(issue.Title, NullIfEmpty(info.Title));
        issue.Number = Pick(issue.Number, NullIfEmpty(info.Number));
        issue.Count = Pick(issue.Count, info.Count > 0 ? info.Count : null);
        issue.Volume = Pick(issue.Volume, info.Volume != 0 ? info.Volume.ToString() : null);
        issue.AlternateSeries = Pick(issue.AlternateSeries, NullIfEmpty(info.AlternateSeries));
        issue.AlternateNumber = Pick(issue.AlternateNumber, NullIfEmpty(info.AlternateNumber));
        issue.AlternateCount = Pick(issue.AlternateCount, info.AlternateCount > 0 ? info.AlternateCount : null);
        issue.StoryArc = Pick(issue.StoryArc, NullIfEmpty(info.StoryArc));
        issue.SeriesGroup = Pick(issue.SeriesGroup, NullIfEmpty(info.SeriesGroup));
        issue.Summary = Pick(issue.Summary, NullIfEmpty(info.Summary));
        issue.Notes = Pick(issue.Notes, NullIfEmpty(info.Notes));
        issue.Review = Pick(issue.Review, NullIfEmpty(info.Review));
        issue.Year = Pick(issue.Year, info.Year > 0 ? info.Year : null);
        issue.Month = Pick(issue.Month, info.Month > 0 ? info.Month : null);
        issue.Day = Pick(issue.Day, info.Day > 0 ? info.Day : null);
        issue.Writer = Pick(issue.Writer, NullIfEmpty(info.Writer));
        issue.Penciller = Pick(issue.Penciller, NullIfEmpty(info.Penciller));
        issue.Inker = Pick(issue.Inker, NullIfEmpty(info.Inker));
        issue.Colorist = Pick(issue.Colorist, NullIfEmpty(info.Colorist));
        issue.Letterer = Pick(issue.Letterer, NullIfEmpty(info.Letterer));
        issue.CoverArtist = Pick(issue.CoverArtist, NullIfEmpty(info.CoverArtist));
        issue.Editor = Pick(issue.Editor, NullIfEmpty(info.Editor));
        issue.Translator = Pick(issue.Translator, NullIfEmpty(info.Translator));
        issue.Publisher = Pick(issue.Publisher, NullIfEmpty(info.Publisher));
        issue.Imprint = Pick(issue.Imprint, NullIfEmpty(info.Imprint));
        if (!onlyIfBlank || !issue.HasAny(IssueTagField.Genre))
        {
            issue.MergeFrom(IssueTagField.Genre, new[] { info.Genre });
        }

        issue.Web = Pick(issue.Web, NullIfEmpty(info.Web));
        issue.PageCount = Pick(issue.PageCount, info.PageCount > 0 ? info.PageCount : null);
        issue.LanguageISO = Pick(issue.LanguageISO, NullIfEmpty(info.LanguageISO));
        issue.Format = Pick(issue.Format, NullIfEmpty(info.Format));
        issue.AgeRating = Pick(issue.AgeRating, NullIfEmpty(info.AgeRating));
        issue.Characters = Pick(issue.Characters, NullIfEmpty(info.Characters));
        issue.Teams = Pick(issue.Teams, NullIfEmpty(info.Teams));
        issue.Locations = Pick(issue.Locations, NullIfEmpty(info.Locations));
        if (!onlyIfBlank || !issue.HasAny(IssueTagField.Tags))
        {
            issue.MergeFrom(IssueTagField.Tags, new[] { info.Tags });
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

public sealed record CeLibraryLoadResult(ComicDatabase Database, IReadOnlyList<CeSmartListDraft> SmartLists);
public sealed record CeSmartListPreviewRow(string SourceName, string ImportedName, bool WillImport, IReadOnlyList<CeImportWarning> Warnings, string? RefusedReason);
public record MigrationPreview(int SeriesCount, int IssueCount, int SeriesWithGuessedContentType, List<SeriesConflictCandidate> ConflictCandidates, IReadOnlyList<CeSmartListPreviewRow>? SmartLists = null);

public record MigrationResult(int SeriesCreated, int IssuesCreated, int SeriesWithGuessedContentType, int SeriesMerged, int ConflictsPending, int SmartListsCreated = 0, int SmartListsRejected = 0, IReadOnlyList<string>? SmartListWarnings = null);

public record MigrationOptions
{
    public Dictionary<string, int> MergeIntoExisting { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public List<List<string>> MergeGroups { get; init; } = new();

    public HashSet<SeriesConflictCandidate> ResolvedKeepSeparate { get; init; } = new();
}
