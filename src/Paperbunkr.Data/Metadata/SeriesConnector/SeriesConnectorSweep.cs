using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.SeriesConnector;

public sealed record SeriesConnectorSummary(int Created, int Updated, int Removed)
{
    public bool Changed => Created + Removed > 0;

    public string Text => !Changed
        ? "No new relations"
        : $"{Created} relation{(Created == 1 ? "" : "s")} found · {Removed} removed";
}

public static class SeriesConnectorSweep
{
    public static IReadOnlyList<InferredSeriesRelation> InferLocal(SeriesConnectorSnapshot snapshot) =>
        VolumeChainInference.Infer(snapshot)
            .Concat(CompanionSuffixInference.Infer(snapshot))
            .Concat(SlashTitleInference.Infer(snapshot))
            .Concat(EventTieInInference.Infer(snapshot))
            .Where(r => r.Confidence >= InferredSeriesRelation.AutomaticThreshold)
            .ToList();

    public static SeriesConnectorSummary Run(Func<PaperbunkrDbContext> contextFactory)
    {
        using var context = contextFactory();
        var snapshot = SeriesConnectorSnapshot.Load(context);
        var wanted = InferLocal(snapshot).Concat(MetronAssociationMapping.Map(context, snapshot)).ToList();
        return Apply(context, wanted);
    }

    public static SeriesConnectorSummary Apply(PaperbunkrDbContext context, IReadOnlyList<InferredSeriesRelation> wanted)
    {
        var byKey = new Dictionary<(int Low, int High, RelationType Type, RelationEvidenceProvider Provider, string? SourceId), InferredSeriesRelation>();
        foreach (var w in wanted)
        {
            var key = (w.Pair.Low, w.Pair.High, w.Type, w.Provider, w.ProviderSourceId);
            if (!byKey.TryGetValue(key, out var existing) || w.Confidence > existing.Confidence)
            {
                byKey[key] = w;
            }
        }

        var relations = context.MediaRelations.Include(m => m.Evidence)
            .Where(m => m.SourceSeriesId != null && m.TargetSeriesId != null)
            .ToList();
        int created = 0, updated = 0, removed = 0;

        foreach (var w in byKey.Values)
        {
            var relation = relations.FirstOrDefault(m => m.RelationType == w.Type
                && SeriesConnectorGuards.Pair(m.SourceSeriesId!.Value, m.TargetSeriesId!.Value) == w.Pair);
            bool isNew = relation is null;
            if (relation is null)
            {
                relation = new MediaRelation { SourceSeriesId = w.SourceSeriesId, TargetSeriesId = w.TargetSeriesId, RelationType = w.Type };
                context.MediaRelations.Add(relation);
                relations.Add(relation);
            }

            string providerType = ProviderTypeFor(w);
            var evidence = relation.Evidence.FirstOrDefault(e => IsOwned(e) && e.Provider == w.Provider && e.ProviderSourceId == w.ProviderSourceId);
            if (evidence is null)
            {
                relation.Evidence.Add(new RelationEvidence
                {
                    MediaRelation = relation, Provider = w.Provider, ProviderRelationType = providerType, ProviderSourceId = w.ProviderSourceId,
                    Confidence = w.Confidence, RetrievedAt = DateTime.UtcNow,
                });
                if (isNew)
                {
                    created++;
                }
                else
                {
                    updated++;
                }
            }
            else if (evidence.ProviderRelationType != providerType || evidence.Confidence != w.Confidence)
            {
                evidence.ProviderRelationType = providerType;
                evidence.Confidence = w.Confidence;
                evidence.RetrievedAt = DateTime.UtcNow;
                updated++;
            }
        }

        var keep = byKey.Values
            .Select(w => (w.Pair, w.Type, w.Provider, w.ProviderSourceId))
            .ToHashSet();
        foreach (var relation in relations.ToList())
        {
            var pair = SeriesConnectorGuards.Pair(relation.SourceSeriesId!.Value, relation.TargetSeriesId!.Value);
            var stale = relation.Evidence.Where(e => IsOwned(e) && !keep.Contains((pair, relation.RelationType, e.Provider, e.ProviderSourceId))).ToList();
            if (stale.Count == 0)
            {
                continue;
            }

            foreach (var evidence in stale)
            {
                relation.Evidence.Remove(evidence);
                if (evidence.Id != 0)
                {
                    context.RelationEvidence.Remove(evidence);
                }
            }

            if (relation.Evidence.Count == 0)
            {
                context.MediaRelations.Remove(relation);
                removed++;
            }
            else
            {
                updated++;
            }
        }

        context.SaveChanges();

        SeriesRelationSuggestions.Invalidate();
        return new SeriesConnectorSummary(created, updated, removed);
    }

    public static bool IsOwned(RelationEvidence evidence) =>
        evidence.Provider == RelationEvidenceProvider.Inferred
        || (evidence.Provider == RelationEvidenceProvider.Metron && evidence.ProviderRelationType == MetronAssociationMapping.ProviderRelationType);

    private static string ProviderTypeFor(InferredSeriesRelation w) =>
        w.Provider == RelationEvidenceProvider.Metron ? MetronAssociationMapping.ProviderRelationType : w.Reason;
}
