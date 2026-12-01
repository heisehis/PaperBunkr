using System.Linq;
using System.Text.RegularExpressions;
using cYo.Common.Text;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class IssueMetadataExtensions
{
    public const double ReadThresholdPercent = 95;

    public static double ReadPercentage(this Issue issue)
    {
        if (issue.LastPageRead is not > 0 || issue.PageCount is not > 0)
        {
            return 0;
        }

        double raw = 100.0 * (issue.LastPageRead.Value + 1) / issue.PageCount.Value;
        return double.Clamp(raw, 1, 100);
    }

    public static bool HasBeenRead(this Issue issue) => issue.ReadPercentage() >= ReadThresholdPercent;

    public static bool IsUnread(this Issue issue) => issue.LastPageRead is not > 0;

    public static bool IsInProgress(this Issue issue) => !issue.IsUnread() && issue.ReadPercentage() < ReadThresholdPercent;

    public static string? EffectiveTitle(this Issue issue) => issue.Title ?? AcceptedProposalValue(issue, MetadataProposalField.Title);

    public static string? EffectiveFormat(this Issue issue) => issue.Format ?? AcceptedProposalValue(issue, MetadataProposalField.Format);

    public static bool IsSpecial(this Issue issue) => SpecialFormatCatalog.IsSpecial(issue.Format);

    public static string? EffectiveVolume(this Issue issue) => issue.Volume ?? AcceptedProposalValue(issue, MetadataProposalField.Volume);

    public static string? EffectiveNumber(this Issue issue) => issue.Number ?? AcceptedProposalValue(issue, MetadataProposalField.Number);

    public static int? EffectiveCount(this Issue issue) => issue.Count ?? ParseIntOrNull(AcceptedProposalValue(issue, MetadataProposalField.Count));

    public static int? EffectiveYear(this Issue issue) => issue.Year ?? ParseIntOrNull(AcceptedProposalValue(issue, MetadataProposalField.Year));

    private static string? AcceptedProposalValue(Issue issue, MetadataProposalField field) =>
        issue.MetadataProposals
            .Where(p => p.Field == field && p.Status == MetadataProposalStatus.Accepted)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefault()?.ProposedValue;

    private static int? ParseIntOrNull(string? value) => int.TryParse(value, out int n) ? n : null;

    public static float? NumberSortKey(this Issue issue) => SortKey(issue.EffectiveNumber());

    public static float? VolumeSortKey(this Issue issue) => SortKey(issue.EffectiveVolume());

    private static float? SortKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        float fraction = FractionGlyphValue(value);
        var parsed = new TextNumberFloat(value);
        if (parsed.IsNumber)
        {
            return parsed.Number + fraction;
        }

        return fraction > 0 ? fraction : null;
    }

    private static float FractionGlyphValue(string value)
    {
        if (value.Contains('¼'))
        {
            return 0.25f;
        }

        if (value.Contains('½'))
        {
            return 0.5f;
        }

        return value.Contains('¾') ? 0.75f : 0f;
    }

    private static readonly Regex AlphaNumericPattern = new(@"^\d+[A-Za-z]+$", RegexOptions.Compiled);

    public static IssueNumberType NumberType(this Issue issue)
    {
        string? value = issue.EffectiveNumber();
        if (string.IsNullOrWhiteSpace(value))
        {
            return IssueNumberType.Unknown;
        }

        if (value.Contains('½') || value.Contains('¼') || value.Contains('¾'))
        {
            return IssueNumberType.Fraction;
        }

        if (value.Contains("annual", System.StringComparison.OrdinalIgnoreCase))
        {
            return IssueNumberType.Annual;
        }

        if (value.Contains("special", System.StringComparison.OrdinalIgnoreCase))
        {
            return IssueNumberType.Special;
        }

        if (AlphaNumericPattern.IsMatch(value))
        {
            return IssueNumberType.AlphaNumeric;
        }

        if (new TextNumberFloat(value).IsNumber)
        {
            return IssueNumberType.Numeric;
        }

        return IssueNumberType.Text;
    }

    public static System.DateTime? PublishedDate(this Issue issue)
    {
        if (issue.EffectiveYear() is not int year || year <= 0)
        {
            return null;
        }

        int month = issue.Month is > 0 ? issue.Month.Value : 1;
        int day = issue.Day is > 0 ? issue.Day.Value : 1;
        try
        {
            return new System.DateTime(year, month, day);
        }
        catch (System.ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public static PublicationDatePrecision DatePrecision(this Issue issue)
    {
        if (issue.EffectiveYear() is not > 0)
        {
            return PublicationDatePrecision.Unknown;
        }

        if (issue.Day is > 0)
        {
            return PublicationDatePrecision.Day;
        }

        return issue.Month is > 0 ? PublicationDatePrecision.Month : PublicationDatePrecision.Year;
    }

    public static string? FileName(this Issue issue) =>
        string.IsNullOrEmpty(issue.FilePath) ? null : System.IO.Path.GetFileName(issue.FilePath);

    public static string? FileDirectory(this Issue issue) =>
        string.IsNullOrEmpty(issue.FilePath) ? null : System.IO.Path.GetDirectoryName(issue.FilePath);

    public static string? FileFormat(this Issue issue)
    {
        if (string.IsNullOrEmpty(issue.FilePath))
        {
            return null;
        }

        string ext = System.IO.Path.GetExtension(issue.FilePath).TrimStart('.');
        return string.IsNullOrEmpty(ext) ? null : ext.ToLowerInvariant();
    }

    public static bool IsLinked(this Issue issue) => !string.IsNullOrEmpty(issue.FilePath);

    public static async System.Threading.Tasks.Task<string?> SniffActualFileFormatAsync(this Issue issue)
    {
        if (string.IsNullOrEmpty(issue.FilePath) || !System.IO.File.Exists(issue.FilePath))
        {
            return null;
        }

        byte[] header = new byte[8];
        await using var stream = System.IO.File.OpenRead(issue.FilePath);
        int read = await stream.ReadAsync(header.AsMemory(0, header.Length));
        if (read < 4)
        {
            return null;
        }

        if (header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04)
        {
            return "zip";
        }

        if (header[0] == 0x52 && header[1] == 0x61 && header[2] == 0x72 && header[3] == 0x21)
        {
            return "rar";
        }

        if (read >= 6 && header[0] == 0x37 && header[1] == 0x7A && header[2] == 0xBC && header[3] == 0xAF && header[4] == 0x27 && header[5] == 0x1C)
        {
            return "7z";
        }

        if (header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46)
        {
            return "pdf";
        }

        return null;
    }
}
