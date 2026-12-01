using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.SeriesConnector;

public sealed record InferredSeriesRelation(
    int SourceSeriesId,
    int TargetSeriesId,
    RelationType Type,
    decimal Confidence,
    string Reason,
    RelationEvidenceProvider Provider = RelationEvidenceProvider.Inferred,
    string? ProviderSourceId = null)
{
    public const decimal AutomaticThreshold = 0.75m;

    public (int Low, int High) Pair => SeriesConnectorGuards.Pair(SourceSeriesId, TargetSeriesId);
}
