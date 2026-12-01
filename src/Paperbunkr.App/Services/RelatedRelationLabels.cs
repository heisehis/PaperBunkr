using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata.SeriesConnector;

namespace Paperbunkr.App.Services;

public static class RelatedRelationLabels
{
    public static string For(RelationType displayType, IReadOnlyCollection<RelationEvidence> evidence, bool cardIsSource)
    {
        bool fromGcd = evidence.Any(e => e.Provider == RelationEvidenceProvider.Gcd);
        string typeLabel = RelationTypeOption.FormatLabel(displayType);
        if (evidence.Count == 0 || evidence.Any(e => e.Provider == RelationEvidenceProvider.User))
        {
            return typeLabel + (fromGcd ? " · GCD" : string.Empty);
        }

        if (evidence.FirstOrDefault(e => e.Provider == RelationEvidenceProvider.Inferred && !string.IsNullOrWhiteSpace(e.ProviderRelationType)) is { } inferred)
        {
            string reason = cardIsSource ? inferred.ProviderRelationType! : TargetWording(inferred.ProviderRelationType!, displayType);
            return reason + (fromGcd ? " · GCD" : string.Empty);
        }

        if (evidence.Any(e => SeriesConnectorSweep.IsOwned(e) && e.Provider == RelationEvidenceProvider.Metron))
        {
            return "Metron";
        }

        return fromGcd ? typeLabel + " · GCD" : typeLabel;
    }

    private static string TargetWording(string reason, RelationType displayType) => reason switch
    {
        VolumeChainInference.Reason => "Earlier volume",
        _ when displayType == RelationType.SideStory => "Main series",
        _ => reason,
    };
}
