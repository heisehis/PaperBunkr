namespace Paperbunkr.Data.ReadingLists.Matching;

public sealed record ImportReport(
    int? Reported,
    int Parsed,
    int MatchedById,
    int MatchedByMetadata,
    int NeedsChoice,
    int Missing,
    IReadOnlyList<string> Duplicates,
    IReadOnlyList<string> Skipped)
{
    public int Matched => MatchedById + MatchedByMetadata;

    public bool Incomplete => Reported is int reported && reported > Parsed + Skipped.Count;

    public string Summary
    {
        get
        {
            var parts = new List<string>
            {
                MatchedById > 0 && MatchedByMetadata > 0 ? $"{Matched} matched ({MatchedById} by id)"
                    : MatchedById > 0 ? $"{Matched} matched by id"
                    : $"{Matched} matched",
            };
            Add(parts, NeedsChoice, NeedsChoice == 1 ? "needs a choice" : "need a choice");
            Add(parts, Missing, "missing");
            Add(parts, Duplicates.Count, Duplicates.Count == 1 ? "duplicate" : "duplicates");
            Add(parts, Skipped.Count, "skipped");

            string text = string.Join(", ", parts) + ".";
            if (Incomplete)
            {
                text += $" Incomplete: the source lists {Reported} entries and {Parsed + Skipped.Count} were received.";
            }

            return text;
        }
    }

    public string? Details(int most = 3)
    {
        var lines = new List<string>();
        Name(lines, "Duplicate", Duplicates, most);
        Name(lines, "Skipped", Skipped, most);
        return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    private static void Add(List<string> parts, int count, string what)
    {
        if (count > 0)
        {
            parts.Add($"{count} {what}");
        }
    }

    private static void Name(List<string> lines, string label, IReadOnlyList<string> names, int most)
    {
        lines.AddRange(names.Take(most).Select(n => $"{label}: {n}"));
        if (names.Count > most)
        {
            lines.Add($"…and {names.Count - most} more {label.ToLowerInvariant()}.");
        }
    }
}
