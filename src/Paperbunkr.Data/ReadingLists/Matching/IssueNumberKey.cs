using System.Text.RegularExpressions;

namespace Paperbunkr.Data.ReadingLists.Matching;

public static partial class IssueNumberKey
{
    public static string Of(string? number)
    {
        string s = Whitespace().Replace((number ?? string.Empty).Trim().TrimStart('#').Trim(), " ").ToLowerInvariant();
        if (s.Length == 0)
        {
            return string.Empty;
        }

        s = s.Replace("½", "1/2").Replace("¼", "1/4").Replace("¾", "3/4");
        switch (s)
        {
            case "1/2": return "0.5";
            case "1/4": return "0.25";
            case "3/4": return "0.75";
        }

        var numeric = LeadingNumber().Match(s);
        string rest = numeric.Success ? numeric.Groups["rest"].Value : string.Empty;
        if (!numeric.Success || (numeric.Groups["whole"].Length == 0 && !rest.StartsWith('.')))
        {
            return s;
        }

        string whole = numeric.Groups["whole"].Value.TrimStart('0');
        return (whole.Length == 0 ? "0" : whole) + numeric.Groups["rest"].Value;
    }

    public static bool Same(string? a, string? b)
    {
        string x = Of(a);
        return x.Length > 0 && x == Of(b);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^(?<whole>\d*)(?<rest>(\.\d+)?([^\d.].*|\..*)?)$")]
    private static partial Regex LeadingNumber();
}
