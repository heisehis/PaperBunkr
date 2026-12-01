namespace Paperbunkr.Data.Entities;

public enum SmartListOperator
{
    Is,
    IsNot,
    Contains,
    ContainsAny,
    ContainsAll,
    StartsWith,
    EndsWith,
    GreaterThan,
    LessThan,
    InRange,
    IsAfter,
    IsBefore,
    WithinLastDays,
    DateInRange,

    ListContains,

    RegularExpression,
}
