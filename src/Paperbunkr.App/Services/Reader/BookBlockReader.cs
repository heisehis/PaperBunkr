using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace Paperbunkr.App.Services.Reader;

public sealed record BookBlock(string BlockId, string Text, int Offset);

public static class BookBlockReader
{
    private static readonly Regex Block = new(
        @"<(?<tag>p|h[1-6]|li|blockquote)\b(?<attrs>[^>]*?)\bid\s*=\s*""(?<id>pb-p\d+)""(?<rest>[^>]*)>(?<inner>.*?)</\k<tag>\s*>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private static readonly Regex NestedBlock = new(@"<(p|h[1-6]|li|blockquote)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Tags = new(@"<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    public static IReadOnlyList<BookBlock> Read(string? html)
    {
        var blocks = new List<BookBlock>();
        if (!string.IsNullOrWhiteSpace(html))
        {
            Collect(html, 0, blocks);
        }

        return blocks;
    }

    private static void Collect(string html, int baseOffset, List<BookBlock> blocks)
    {
        foreach (Match match in Block.Matches(html))
        {
            var inner = match.Groups["inner"];
            if (NestedBlock.IsMatch(inner.Value))
            {
                Collect(inner.Value, baseOffset + inner.Index, blocks);
                continue;
            }

            string text = Spaces.Replace(WebUtility.HtmlDecode(Tags.Replace(inner.Value, " ")), " ").Trim();
            if (text.Length > 0 && text.Any(char.IsLetterOrDigit))
            {
                blocks.Add(new BookBlock(match.Groups["id"].Value, text, baseOffset + match.Index));
            }
        }
    }
}
