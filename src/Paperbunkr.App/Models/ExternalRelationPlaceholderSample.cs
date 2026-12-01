namespace Paperbunkr.App.Models;

public sealed class ExternalRelationPlaceholderSample
{
    public required string TargetTitle { get; init; }
    public required string RelationTypeLabel { get; init; }
    public string? TargetUrl { get; init; }

    public string? SourceLabel { get; init; }

    public bool HasUrl => !string.IsNullOrEmpty(TargetUrl);

    public bool HasSourceLabel => !string.IsNullOrEmpty(SourceLabel);

    public string LinkTip => SourceLabel is "GCD" ? $"View on the Grand Comics Database · {TargetUrl}" : TargetUrl ?? string.Empty;
}
