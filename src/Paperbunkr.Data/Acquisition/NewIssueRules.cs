namespace Paperbunkr.Data.Acquisition;

public enum ReleaseFormat
{
    Unknown,
    Ongoing,
    Limited,
    OneShot,
    Collected,
    Other,
}

public static class NewIssueRules
{
    public static ReleaseFormat FormatOf(string? seriesType)
    {
        if (string.IsNullOrWhiteSpace(seriesType))
        {
            return ReleaseFormat.Unknown;
        }

        string t = seriesType.Trim().ToLowerInvariant();
        if (t.Contains("one-shot") || t.Contains("one shot") || t.Contains("oneshot"))
        {
            return ReleaseFormat.OneShot;
        }

        if (t.Contains("limited") || t.Contains("mini") || t.Contains("maxi"))
        {
            return ReleaseFormat.Limited;
        }

        if (t.Contains("trade") || t.Contains("hard") || t.Contains("graphic") || t.Contains("omnibus") || t == "tpb" || t == "hc")
        {
            return ReleaseFormat.Collected;
        }

        if (t.Contains("ongoing") || t.Contains("cancelled") || t.Contains("canceled"))
        {
            return ReleaseFormat.Ongoing;
        }

        return ReleaseFormat.Other;
    }

    public static bool IsNumberOne(string? issueNumber) => IssueNumbers.Equal(issueNumber, "1");

    public static bool IsNewNumberOne(string? issueNumber, string? seriesType) =>
        IsNumberOne(issueNumber) && FormatOf(seriesType) is ReleaseFormat.Unknown or ReleaseFormat.Ongoing or ReleaseFormat.Limited or ReleaseFormat.OneShot;

    public static string Label(ReleaseFormat format) => format switch
    {
        ReleaseFormat.Ongoing => "Ongoing",
        ReleaseFormat.Limited => "Limited",
        ReleaseFormat.OneShot => "One-shot",
        ReleaseFormat.Collected => "Collected",
        ReleaseFormat.Other => "Other",
        _ => "Unknown",
    };
}
