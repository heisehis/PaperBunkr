using System.Globalization;
using System.Text;

namespace Paperbunkr.Daemon.Tests.Import;

internal static class LegacyNameTemplate
{
    public static readonly string[] KnownTokens =
    {
        "series", "title", "volume", "volumeyear", "number", "year", "month", "day", "format", "publisher", "filename",
    };

    public static string Format(string template, Func<string, string?> getValue)
    {
        return Format(template, getValue, out _).Trim();
    }

    public static string? Validate(string template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return "The naming template can't be empty.";
        }

        int square = 0, brace = 0;
        var token = new StringBuilder();
        for (int i = 0; i < template.Length; i++)
        {
            char c = template[i];
            if (c == '\\')
            {
                i++;
                continue;
            }

            if (brace > 0)
            {
                if (c == '{') return "Braces can't be nested.";
                if (c == '}')
                {
                    brace--;
                    var name = token.ToString().Split(':')[0].Trim().ToLowerInvariant();
                    if (!KnownTokens.Contains(name))
                    {
                        return $"Unknown token {{{name}}}. Known: {string.Join(", ", KnownTokens.Select(t => "{" + t + "}"))}.";
                    }

                    token.Clear();
                }
                else
                {
                    token.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '{': brace++; break;
                case '}': return "There is a } with no matching {.";
                case '[': square++; break;
                case ']':
                    if (--square < 0) return "There is a ] with no matching [.";
                    break;
            }
        }

        if (brace > 0) return "A { is never closed.";
        if (square > 0) return "A [ is never closed.";
        return null;
    }

    public static string FormatPath(string template, Func<string, string?> getValue, string extension)
    {
        var text = Format(template, getValue);
        var segments = text.Split('/', StringSplitOptions.None)
            .Select(SanitizeSegment)
            .Where(s => s.Length > 0)
            .ToList();

        if (segments.Count == 0)
        {
            segments.Add("Unnamed");
        }

        segments[^1] += extension.StartsWith('.') || extension.Length == 0 ? extension : "." + extension;
        return string.Join('/', segments);
    }

    public static string SanitizeSegment(string segment)
    {
        var sb = new StringBuilder(segment.Length);
        foreach (char c in segment)
        {
            sb.Append(c < ' ' || "\\:*?\"<>|".Contains(c) ? (c == ':' ? '-' : '_') : c);
        }

        var text = sb.ToString().Trim().TrimEnd('.', ' ');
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

    private static string Format(string template, Func<string, string?> getValue, out bool success)
    {
        var sb = new StringBuilder();
        success = true;

        for (int i = 0; i < template.Length; i++)
        {
            char c = template[i];
            switch (c)
            {
                case '[':
                {
                    var group = GetPart(template, ref i, '[', ']');
                    var value = Format(group, getValue, out bool groupSuccess);
                    if (groupSuccess)
                    {
                        sb.Append(value);
                    }

                    break;
                }

                case '{':
                {
                    var value = FormatToken(GetPart(template, ref i, '{', '}'), getValue);
                    success &= !string.IsNullOrEmpty(value);
                    sb.Append(value);
                    break;
                }

                case '\\':
                    if (i + 1 < template.Length)
                    {
                        sb.Append(template[++i]);
                    }

                    break;

                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    private static string FormatToken(string token, Func<string, string?> getValue)
    {
        var parts = token.Split(':');
        var value = getValue(parts[0].Trim().ToLowerInvariant());
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (parts.Length > 1 && long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long whole))
        {
            try
            {
                return whole.ToString(parts[1], CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                return value;
            }
        }

        return value;
    }

    private static string GetPart(string text, ref int index, char open, char close)
    {
        int depth = 0, start = index + 1, end = text.Length;
        while (index < text.Length)
        {
            char c = text[index];
            if (c == '\\')
            {
                index += 2;
                continue;
            }

            if (c == open)
            {
                if (depth++ == 0)
                {
                    start = index + 1;
                }
            }
            else if (c == close && --depth == 0)
            {
                end = index;
                break;
            }

            index++;
        }

        return start <= end && end <= text.Length ? text[start..end] : string.Empty;
    }
}
