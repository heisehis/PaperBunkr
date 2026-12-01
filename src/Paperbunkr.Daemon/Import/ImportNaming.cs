using System.Globalization;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Naming;

namespace Paperbunkr.Daemon.Import;

public static class ImportNaming
{
    public const string DefaultTemplate = AcquisitionSettings.DefaultRenameTemplate;

    public static string FormatPath(string template, WatchedSeries watched, WantedIssue wanted, string sourcePath, string extension)
    {
        var (issue, context) = Build(watched, wanted, sourcePath);
        return ToPath(TemplateEvaluator.Evaluate(template, issue, context), extension);
    }

    public static string? Validate(string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return "The naming template can't be empty.";
        }

        try
        {
            var (issue, context) = Build(SampleSeries, SampleIssue, "Spawn 263 (2016).cbr");
            var text = TemplateEvaluator.Evaluate(template, issue, context);
            if (text.Contains('{') || text.Contains('}'))
            {
                return "The template has an unbalanced { or } (a token looks like {<series>}).";
            }

            return null;
        }
        catch (NotSupportedException ex)
        {
            return ex.Message;
        }
    }

    public static string Preview(string template) => Validate(template) ?? FormatPath(template, SampleSeries, SampleIssue, "Spawn 263 (2016).cbr", ".cbz");

    private static readonly WatchedSeries SampleSeries = new() { Name = "Spawn", Publisher = "Image", StartYear = 1992 };

    private static readonly WantedIssue SampleIssue = new() { IssueNumber = "263", Name = "Endgame", StoreDate = new DateTime(2016, 5, 4) };

    private static (Issue Issue, TemplateContext Context) Build(WatchedSeries watched, WantedIssue wanted, string sourcePath)
    {
        var issue = new Issue
        {
            Series = new Series { Name = watched.Name },
            Publisher = watched.Publisher,
            Title = wanted.Name,
            Volume = watched.StartYear is int y ? $"v{y}" : null,
            Number = wanted.IssueNumber,
            Year = wanted.StoreDate?.Year,
            Month = wanted.StoreDate?.Month,
            Day = wanted.StoreDate?.Day,
        };

        var context = new TemplateContext
        {
            PadDecimals = false,
            Extra = new Dictionary<string, string?>
            {
                ["volumeyear"] = watched.StartYear?.ToString(CultureInfo.InvariantCulture),
                ["filename"] = Path.GetFileNameWithoutExtension(sourcePath),
            },
        };

        return (issue, context);
    }

    private static string ToPath(string evaluated, string extension)
    {
        var segments = evaluated.Split('/', '\\')
            .Select(segment => MakeSafe(Sanitizer.SanitizeSegment(segment)))
            .Where(segment => segment.Length > 0)
            .ToList();

        if (segments.Count == 0)
        {
            segments.Add("Unnamed");
        }

        segments[^1] += extension.StartsWith('.') || extension.Length == 0 ? extension : "." + extension;
        return string.Join('/', segments);
    }

    public static string MakeSafe(string segment)
    {
        var text = segment.Trim().TrimEnd('.', ' ');
        if (text.Length == 0)
        {
            return string.Empty;
        }

        var stem = text.Split('.')[0].ToUpperInvariant();
        if (Reserved.Contains(stem))
        {
            text = "_" + text;
        }

        return text.Length > 120 ? text[..120].TrimEnd('.', ' ') : text;
    }

    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };
}
