using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Naming;

public static partial class TemplateParser
{
    [GeneratedRegex(@"\{(?<prefix>[^{}<]*)<(?<name>[^\d\s(>]*)(?<args>\d*|(?:\([^){}]*\))*)>(?<postfix>[^{}]*)\}")]
    private static partial Regex TokenGroupRegex();

    public static IReadOnlyList<TemplateNode> Parse(string template)
    {
        var nodes = new List<TemplateNode>();
        int cursor = 0;

        foreach (Match match in TokenGroupRegex().Matches(template))
        {
            if (match.Index > cursor)
            {
                nodes.Add(new LiteralNode(template[cursor..match.Index]));
            }

            nodes.Add(ParseTokenGroup(match));
            cursor = match.Index + match.Length;
        }

        if (cursor < template.Length)
        {
            nodes.Add(new LiteralNode(template[cursor..]));
        }

        return nodes;
    }

    private static TokenNode ParseTokenGroup(Match match)
    {
        string prefix = match.Groups["prefix"].Value;
        string rawName = match.Groups["name"].Value;
        string args = match.Groups["args"].Value;
        string postfix = match.Groups["postfix"].Value;

        TokenGroupKind kind = TokenGroupKind.Normal;
        string name = rawName;
        if (rawName.StartsWith('?'))
        {
            kind = TokenGroupKind.Conditional;
            name = rawName[1..];
        }
        else if (rawName.StartsWith('!'))
        {
            kind = TokenGroupKind.Inversion;
            name = rawName[1..];
        }

        return new TokenNode(prefix, name, args, postfix, kind);
    }
}
