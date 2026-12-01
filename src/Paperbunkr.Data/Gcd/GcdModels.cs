using System.Text.Json.Serialization;

namespace Paperbunkr.Data.Gcd;

public sealed record GcdSeries(int Id, string Name, int? YearBegan, int? YearEnded, string? Publisher, string? Language, int IssueCount);

public sealed record GcdIssue(int Id, int SeriesId, string Number, string? KeyDate, string? OnSaleDate);

public sealed record GcdBond(int OriginId, int TargetId, int? OriginIssueId, int? TargetIssueId, string BondType);

public sealed record GcdManifest(
    [property: JsonPropertyName("dumpDate")] string DumpDate,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("sizeBytes")] long SizeBytes,
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion);

public enum GcdMatchSourceKind
{
    Metron = 0,

    Name = 1,
}

public static class GcdLinks
{
    public static string Series(int gcdSeriesId) => $"https://www.comics.org/series/{gcdSeriesId}/";

    public static string Issue(int gcdIssueId) => $"https://www.comics.org/issue/{gcdIssueId}/";

    public const string Attribution = "Grand Comics Database™ (https://www.comics.org)";

    public const string Licence = "CC BY-SA 4.0";

    public const string LicenceUrl = "https://creativecommons.org/licenses/by-sa/4.0/";

    public static int? DateKey(string? gcdDate)
    {
        if (string.IsNullOrWhiteSpace(gcdDate) || gcdDate.Length < 4 || !int.TryParse(gcdDate.AsSpan(0, 4), out int year) || year <= 0)
        {
            return null;
        }

        int month = gcdDate.Length >= 7 && int.TryParse(gcdDate.AsSpan(5, 2), out int m) && m is >= 1 and <= 12 ? m : 0;
        return (year * 100) + month;
    }
}
