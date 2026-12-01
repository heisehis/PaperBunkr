namespace Paperbunkr.Data.Naming;

public enum TokenGroupKind
{
    Normal,
    Conditional,
    Inversion,
}

public abstract record TemplateNode;

public sealed record LiteralNode(string Text) : TemplateNode;

public sealed record TokenNode(string Prefix, string Name, string Args, string Postfix, TokenGroupKind Kind) : TemplateNode;
