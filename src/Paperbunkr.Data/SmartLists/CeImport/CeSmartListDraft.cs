using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists.CeImport;

public enum CeWarningEffect
{
    Widened,
    Narrowed,

    Approximated,
}

public sealed record CeImportWarning(string ListName, string ConditionType, string Detail, CeWarningEffect Effect)
{
    public override string ToString() => $"{ListName}: {ConditionType} {Detail} ({Effect switch { CeWarningEffect.Widened => "list may match more", CeWarningEffect.Narrowed => "list may match fewer", _ => "list may differ" }})";
}

public sealed class CeSmartListDraft
{
    public required string Name { get; init; }

    public required SmartList List { get; init; }

    public required IReadOnlyList<CeImportWarning> Warnings { get; init; }

    public bool IsEmpty { get; init; }
}
