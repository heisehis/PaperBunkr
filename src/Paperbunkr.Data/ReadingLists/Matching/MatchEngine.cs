using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ReadingLists.Matching;

public static class MatchEngine
{
    private const int YearTolerance = 1;

    public static MatchResult Match(ComicReference reference, LibraryIndex library)
    {
        var byComicVine = library.WithProviderId(ComicProvider.ComicVine, reference.ComicVineIssueId);
        var byMetron = library.WithProviderId(ComicProvider.Metron, reference.MetronIssueId);
        var byVerseDb = library.WithProviderId(ComicProvider.VerseDB, reference.VerseDbIssueId);
        if (byComicVine.Count > 0 || byMetron.Count > 0 || byVerseDb.Count > 0)
        {
            return MatchById(reference, byComicVine, byMetron, byVerseDb);
        }

        return MatchByMetadata(reference, library);
    }

    private static MatchResult MatchById(ComicReference reference, IReadOnlyList<LibraryIssue> byComicVine, IReadOnlyList<LibraryIssue> byMetron, IReadOnlyList<LibraryIssue> byVerseDb)
    {
        var supplied = new[] { byComicVine, byMetron, byVerseDb }.Where(rows => rows.Count > 0).ToList();
        var both = supplied.Skip(1).Aggregate(supplied[0].AsEnumerable(), (common, rows) => common.Intersect(rows)).ToList();
        bool disagree = supplied.Count > 1 && both.Count == 0;
        var found = both.Count > 0 ? both : supplied.SelectMany(rows => rows).Distinct().ToList();

        var comics = Copies(found)
            .Select(copy => new MatchCandidate(copy, [new MatchEvidence(EvidenceKind.Agrees,
                byComicVine.Contains(copy) ? "ComicVine id" : byMetron.Contains(copy) ? "Metron id" : "VerseDB id")]))
            .ToList();

        return new MatchResult(reference, disagree || comics.Count > 1 ? MatchClass.Conflict : MatchClass.Verified, comics, ById: true);
    }

    private static MatchResult MatchByMetadata(ComicReference reference, LibraryIndex library)
    {
        string numberKey = reference.NumberKey;
        if (numberKey.Length == 0)
        {
            return new MatchResult(reference, MatchClass.Unresolved, [], ById: false);
        }

        var candidates = Copies(library.InSeries(reference.SeriesKey).Where(i => i.NumberKey == numberKey))
            .Select(issue => new MatchCandidate(issue, Weigh(reference, issue)))
            .OrderBy(c => c.HasConflict)
            .ThenByDescending(c => c.Evidence.Count(e => e.Kind == EvidenceKind.Agrees))
            .ThenBy(c => c.Issue.FileIsMissing)
            .ThenBy(c => c.Issue.Id)
            .ToList();

        if (candidates.Count == 0)
        {
            return new MatchResult(reference, MatchClass.Unresolved, [], ById: false);
        }

        if (candidates.Count == 1)
        {
            return new MatchResult(reference, candidates[0].HasConflict ? MatchClass.Possible : MatchClass.Strong, candidates, ById: false);
        }

        var fitting = candidates.Where(c => !c.HasConflict).ToList();
        var confirmed = fitting.Where(c => c.Agrees("year") || c.Agrees("volume")).ToList();
        if (confirmed.Count == 1)
        {
            var ranked = confirmed.Concat(candidates.Except(confirmed)).ToList();
            return new MatchResult(reference, MatchClass.Strong, ranked, ById: false);
        }

        return new MatchResult(reference, fitting.Count > 1 ? MatchClass.Ambiguous : MatchClass.Possible, candidates, ById: false);
    }

    private static List<MatchEvidence> Weigh(ComicReference reference, LibraryIssue issue)
    {
        var evidence = new List<MatchEvidence>
        {
            new(EvidenceKind.Agrees, "series"),
            new(EvidenceKind.Agrees, "number"),
        };

        if (reference.Year is int wanted && issue.Year is int actual)
        {
            evidence.Add(new MatchEvidence(Math.Abs(wanted - actual) <= YearTolerance ? EvidenceKind.Agrees : EvidenceKind.Conflicts, "year"));
        }
        else
        {
            evidence.Add(new MatchEvidence(EvidenceKind.Unknown, "year"));
        }

        evidence.Add(new MatchEvidence(CompareVolume(reference.Volume, issue.Volume), "volume"));

        if (!string.IsNullOrWhiteSpace(reference.Format) && string.Equals(reference.Format.Trim(), issue.Format?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            evidence.Add(new MatchEvidence(EvidenceKind.Agrees, "format"));
        }

        return evidence;
    }

    private static EvidenceKind CompareVolume(string? wanted, string? actual)
    {
        if (!int.TryParse(wanted?.Trim(), out int w) || !int.TryParse(actual?.Trim(), out int a) || w <= 0 || a <= 0 || (w >= 1000) != (a >= 1000))
        {
            return EvidenceKind.Unknown;
        }

        return w == a ? EvidenceKind.Agrees : EvidenceKind.Conflicts;
    }

    private static IEnumerable<LibraryIssue> Copies(IEnumerable<LibraryIssue> issues) =>
        issues.GroupBy(i => (i.SeriesId, i.NumberKey, i.Volume, i.Year))
            .Select(copies => copies
                .OrderBy(c => c.FileIsMissing)
                .ThenByDescending(c => c.PageCount)
                .ThenByDescending(c => c.FileSize)
                .ThenBy(c => c.Id)
                .First());
}
