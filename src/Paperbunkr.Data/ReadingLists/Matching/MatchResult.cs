namespace Paperbunkr.Data.ReadingLists.Matching;

public enum MatchClass
{
    Verified,

    Strong,

    Possible,

    Ambiguous,

    Conflict,

    Unresolved,
}

public enum EvidenceKind
{
    Agrees,
    Unknown,
    Conflicts,
}

public sealed record MatchEvidence(EvidenceKind Kind, string What);

public sealed record MatchCandidate(LibraryIssue Issue, IReadOnlyList<MatchEvidence> Evidence)
{
    public bool HasConflict => Evidence.Any(e => e.Kind == EvidenceKind.Conflicts);

    public bool Agrees(string what) => Evidence.Any(e => e.Kind == EvidenceKind.Agrees && e.What == what);

    public string Summary => string.Join(" · ", Evidence.Select(e => e.Kind switch
    {
        EvidenceKind.Agrees => e.What is "number" or "series" ? $"same {e.What}" : $"{e.What} agrees",
        EvidenceKind.Conflicts => $"different {e.What}",
        _ => $"{e.What} unknown",
    }));
}

public sealed record MatchResult(ComicReference Reference, MatchClass Class, IReadOnlyList<MatchCandidate> Candidates, bool ById)
{
    public LibraryIssue? AutoLink => Class is MatchClass.Verified or MatchClass.Strong ? Candidates[0].Issue : null;

    public bool NeedsChoice => Class is MatchClass.Possible or MatchClass.Ambiguous or MatchClass.Conflict;
}
