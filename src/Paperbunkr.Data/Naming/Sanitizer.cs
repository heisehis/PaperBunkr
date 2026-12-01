using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Naming;

public static partial class Sanitizer
{
    private static readonly IReadOnlyDictionary<char, string> ReplaceMap = new Dictionary<char, string>
    {
        ['?'] = string.Empty,
        ['/'] = string.Empty,
        ['\\'] = string.Empty,
        ['*'] = string.Empty,
        [':'] = " - ",
        ['<'] = "[",
        ['>'] = "]",
        ['|'] = "!",
        ['"'] = "'",
    };

    [GeneratedRegex(@"\s\s+")]
    private static partial Regex MultipleSpacesRegex();

    public static string SanitizeSegment(string segment)
    {
        var builder = new System.Text.StringBuilder(segment.Length);
        foreach (char c in segment)
        {
            if (char.IsControl(c))
            {
                continue;
            }

            builder.Append(ReplaceMap.TryGetValue(c, out string? replacement) ? replacement : c.ToString());
        }

        string collapsed = MultipleSpacesRegex().Replace(builder.ToString(), " ");
        return collapsed.Trim().TrimEnd('.');
    }

    public static string SanitizeFolderSegment(string segment) => SanitizeSegment(segment).Trim('.', ' ');

    public static string SanitizePath(string relativePath, string emptyFolder = "")
    {
        string[] rawSegments = relativePath.Split(new[] { '/', '\\' }, StringSplitOptions.None);
        IEnumerable<string> sanitized = rawSegments
            .Select(segment => SanitizeFolderSegment(string.IsNullOrWhiteSpace(segment) ? emptyFolder : segment))
            .Where(segment => segment.Length > 0);
        return string.Join(Path.DirectorySeparatorChar, sanitized);
    }

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static bool IsReservedDeviceName(string segment) => ReservedDeviceNames.Contains(segment.Split('.')[0].Trim());
}
