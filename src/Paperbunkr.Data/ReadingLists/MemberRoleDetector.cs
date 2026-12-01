using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ReadingLists;

public enum RoleConfidence
{
    Low,
    High,
}

public sealed record RoleSuggestion(EventMembershipRole Role, RoleConfidence Confidence, string Reason);

public sealed record MemberRoleFacts(
    string? Format,
    string? IssueTitle,
    string? SeriesName,
    string? Number,
    string? Annotation,
    string? DominantSeries,
    int Position,
    int Total,
    string? Summary = null);

public static class MemberRoleDetector
{
    private const int LongArcThreshold = 6;

    private static readonly (EventMembershipRole Role, Regex Pattern, string Word)[] Keywords =
    {
        (EventMembershipRole.Prologue, new Regex(@"\b(prologue|prelude)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "prologue/prelude"),
        (EventMembershipRole.Epilogue, new Regex(@"\bepilogue\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "epilogue"),
        (EventMembershipRole.Aftermath, new Regex(@"\baftermath\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "aftermath"),
        (EventMembershipRole.TieIn, new Regex(@"\btie[\s-]?ins?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "tie-in"),
    };

    private static readonly Regex MinusOne = new(@"\bminus[\s-]?1\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static RoleSuggestion? Detect(MemberRoleFacts facts)
    {
        if (MatchKeyword(facts.Annotation) is { } annotationRole)
        {
            return new RoleSuggestion(annotationRole.Role, RoleConfidence.High, $"Source note: {Trim(facts.Annotation)}");
        }

        if (MatchKeyword(facts.Format) is { } formatRole)
        {
            return new RoleSuggestion(formatRole.Role, RoleConfidence.High, $"Format: {Trim(facts.Format)}");
        }

        if (facts.Format is not null && MinusOne.IsMatch(facts.Format))
        {
            return new RoleSuggestion(EventMembershipRole.Prologue, RoleConfidence.High, $"Format: {Trim(facts.Format)}");
        }

        if (MatchKeyword(facts.IssueTitle) is { } titleRole)
        {
            return new RoleSuggestion(titleRole.Role, RoleConfidence.High, $"Title contains \"{titleRole.Word}\"");
        }

        if (facts.Number is "0" or "-1")
        {
            return new RoleSuggestion(EventMembershipRole.Prologue, RoleConfidence.High, $"Issue number {facts.Number}");
        }

        if (MatchKeyword(facts.Summary) is { } summaryRole)
        {
            return new RoleSuggestion(summaryRole.Role, RoleConfidence.Low, $"Summary mentions \"{summaryRole.Word}\"");
        }

        if (MatchKeyword(facts.SeriesName) is { } seriesRole)
        {
            return new RoleSuggestion(seriesRole.Role, RoleConfidence.Low, $"Series name contains \"{seriesRole.Word}\"");
        }

        if (facts.DominantSeries is { Length: > 0 } dominant
            && facts.SeriesName is { Length: > 0 } series
            && !string.Equals(series, dominant, StringComparison.OrdinalIgnoreCase))
        {
            if (facts.Total >= LongArcThreshold && facts.Position == 0)
            {
                return new RoleSuggestion(EventMembershipRole.Prologue, RoleConfidence.Low, $"First issue of the arc, from {series} rather than {dominant}");
            }

            if (facts.Total >= LongArcThreshold && facts.Position == facts.Total - 1)
            {
                return new RoleSuggestion(EventMembershipRole.Epilogue, RoleConfidence.Low, $"Last issue of the arc, from {series} rather than {dominant}");
            }

            return new RoleSuggestion(EventMembershipRole.TieIn, RoleConfidence.Low, $"From {series}, while most of the arc is {dominant}");
        }

        return null;
    }

    public static string? DominantSeries(IEnumerable<string?> seriesNames)
    {
        var names = seriesNames.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).ToList();
        if (names.Count == 0)
        {
            return null;
        }

        var top = names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).First();
        return top.Count() * 2 > names.Count ? top.Key : null;
    }

    private static (EventMembershipRole Role, string Word)? MatchKeyword(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        foreach ((EventMembershipRole role, Regex pattern, string word) in Keywords)
        {
            if (pattern.IsMatch(text))
            {
                return (role, word);
            }
        }

        return null;
    }

    private static string Trim(string? text) => text is { Length: > 60 } ? text[..60] + "…" : text ?? string.Empty;
}
