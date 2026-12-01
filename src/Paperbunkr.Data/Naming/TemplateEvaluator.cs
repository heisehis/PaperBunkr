using System.Text;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Naming;

public static class TemplateEvaluator
{
    private const int MaxPasses = 20;

    private static readonly Regex TrailingArgRegex = new(@"\(([^(]*)\)$", RegexOptions.Compiled);

    public static string Evaluate(string template, Issue issue, TemplateContext? context = null)
    {
        string current = template;
        for (int pass = 0; pass < MaxPasses; pass++)
        {
            string next = EvaluateOnePass(current, issue, context);
            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return next;
            }

            current = next;
        }

        return current;
    }

    public static string EvaluateNodes(IReadOnlyList<TemplateNode> nodes, Issue issue, TemplateContext? context = null)
    {
        var builder = new StringBuilder();
        foreach (TemplateNode node in nodes)
        {
            switch (node)
            {
                case LiteralNode literal:
                    builder.Append(literal.Text);
                    break;
                case TokenNode token:
                    AppendToken(builder, token, issue, context);
                    break;
            }
        }

        return builder.ToString();
    }

    private static string EvaluateOnePass(string template, Issue issue, TemplateContext? context) =>
        EvaluateNodes(TemplateParser.Parse(template), issue, context);

    private static void AppendToken(StringBuilder builder, TokenNode token, Issue issue, TemplateContext? context)
    {
        switch (token.Kind)
        {
            case TokenGroupKind.Normal:
            {
                string? value = ResolveValue(token.Name, token.Args, issue, context);
                if (!string.IsNullOrEmpty(value))
                {
                    value = value.Replace("/", string.Empty).Replace("\\", string.Empty);
                    builder.Append(token.Prefix).Append(value).Append(token.Postfix);
                }
                else if (context is not null)
                {
                    context.EmptyTokens.Add(token.Name);
                    if (context.EmptyData is { } emptyData
                        && emptyData.FirstOrDefault(e => string.Equals(e.Key, token.Name, StringComparison.OrdinalIgnoreCase)) is { Value.Length: > 0 } fallback)
                    {
                        builder.Append(fallback.Value);
                    }
                }

                break;
            }

            case TokenGroupKind.Conditional:
            {
                (string fieldArgs, string? conditionArg) = SplitTrailingArg(token.Args);
                if (conditionArg is null)
                {
                    throw new NotSupportedException(
                        $"Conditional naming template token '<?{token.Name}{token.Args}>' has no trailing (condition) argument.");
                }

                string value = ResolveValue(token.Name, fieldArgs, issue, context) ?? string.Empty;

                if (conditionArg.StartsWith('!'))
                {
                    string pattern = conditionArg[1..];
                    if (pattern.Length > 0 && PythonReMatch(pattern, value))
                    {
                        builder.Append(token.Prefix).Append(token.Postfix);
                    }
                }
                else if (string.Equals(value, conditionArg, StringComparison.Ordinal))
                {
                    builder.Append(token.Prefix).Append(token.Postfix);
                }

                break;
            }

            case TokenGroupKind.Inversion:
            {
                (string fieldArgs, string? inversionArg) = SplitTrailingArg(token.Args);
                string value = ResolveValue(token.Name, fieldArgs, issue, context) ?? string.Empty;

                bool emit;
                if (string.IsNullOrEmpty(inversionArg))
                {
                    emit = value.Length == 0;
                }
                else if (inversionArg.StartsWith('!'))
                {
                    emit = !PythonReMatch(inversionArg[1..], value);
                }
                else
                {
                    emit = !string.Equals(value, inversionArg, StringComparison.Ordinal);
                }

                if (emit)
                {
                    builder.Append(token.Prefix).Append(token.Postfix);
                }

                break;
            }
        }
    }

    private static (string FieldArgs, string? TrailingArg) SplitTrailingArg(string args)
    {
        if (args.Length == 0)
        {
            return (args, null);
        }

        Match match = TrailingArgRegex.Match(args);
        return match.Success ? (args[..^match.Length], match.Groups[1].Value) : (args, null);
    }

    private static bool PythonReMatch(string pattern, string value)
    {
        Match match = Regex.Match(value, pattern);
        return match.Success && match.Index == 0;
    }

    private static string? ResolveValue(string name, string args, Issue issue, TemplateContext? context)
    {
        if (FieldResolvers.TryResolveMultiValue(name, args, issue, context, out string? multiValue))
        {
            return multiValue;
        }

        if (string.Equals(name, "Custom", StringComparison.Ordinal))
        {
            string key = ExtractFirstParenSegment(args);
            return FieldResolvers.ResolveCustom(issue, key);
        }

        if (FieldResolvers.ByName.TryGetValue(name, out TokenFieldResolver? resolver))
        {
            return resolver(issue, args, context);
        }

        throw new NotSupportedException(
            $"Naming template token '<{name}>' is not supported yet - see FieldResolvers.ByName's own doc comment for exactly which CE tokens aren't implemented in this pass and why.");
    }

    private static string ExtractFirstParenSegment(string args)
    {
        int open = args.IndexOf('(');
        int close = args.IndexOf(')');
        return open >= 0 && close > open ? args[(open + 1)..close] : string.Empty;
    }
}
