namespace Paperbunkr.App.Models;

public sealed class ExternalLinkSample
{
    public required string ProviderLabel { get; init; }
    public required string ExternalId { get; init; }
    public string? Url { get; init; }

    public bool CanApplyCoverDirectly => ProviderLabel != "MangaBaka";
}
