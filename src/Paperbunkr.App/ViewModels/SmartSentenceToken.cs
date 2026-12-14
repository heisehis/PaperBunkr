namespace Paperbunkr.App.ViewModels;

public enum SentenceTokenKind
{
    Word,
    Field,
    Extra,
    Operator,
    Value,
    Value2,
    Connector,
    AddRule,
}

public sealed class SentenceToken
{
    public required SentenceTokenKind Kind { get; init; }

    public required string Text { get; init; }

    public SmartListConditionViewModel? Condition { get; init; }

    public SmartListGroupViewModel? Group { get; init; }

    public bool CanEdit { get; init; }

    public bool IsWord => Kind == SentenceTokenKind.Word;

    public bool IsButton => Kind != SentenceTokenKind.Word;

    public bool IsValue => Kind is SentenceTokenKind.Value or SentenceTokenKind.Value2;

    public bool IsQuiet => Kind is SentenceTokenKind.Connector or SentenceTokenKind.AddRule;

    public string AccessibleName => Kind switch
    {
        SentenceTokenKind.Connector => $"Rules joined by {Text}",
        SentenceTokenKind.AddRule => "Add a rule",
        _ => $"{Kind}: {Text}",
    };
}
