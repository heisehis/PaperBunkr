using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record ScoredMetadataMatch(MetadataSearchResult Result, double Confidence, MatchTier Tier);

public static class MetadataLinkResolver
{
    public static async Task<IReadOnlyList<ScoredMetadataMatch>> SearchAsync(
        IMetadataProvider provider, PaperbunkrDbContext context, int seriesId, string query, CancellationToken cancellationToken)
    {
        var series = context.Series.Include(s => s.Titles).FirstOrDefault(s => s.Id == seriesId);
        if (series is null || string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<ScoredMetadataMatch>();
        }

        var knownTitles = new[] { series.Name }.Concat(series.Titles.Select(t => t.Value)).ToList();
        var results = await provider.SearchAsync(query, cancellationToken).ConfigureAwait(false);

        return results
            .Select(r =>
            {
                double score = TitleMatchScorer.BestScore(knownTitles, r.Title);
                return new ScoredMetadataMatch(r, score, TitleMatchScorer.Tier(score));
            })
            .OrderByDescending(m => m.Confidence)
            .ToList();
    }

    public static async Task<bool> LinkAsync(
        IMetadataProvider provider, PaperbunkrDbContext context, int seriesId, string externalId, CancellationToken cancellationToken, Manga.MangaApplyOptions? options = null, Action<Manga.MangaApplyResult>? onApplied = null)
    {
        var series = context.Series.Include(s => s.Titles).Include(s => s.Credits).Include(s => s.SeriesTags).AsSplitQuery().FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return false;
        }

        var metadata = await provider.GetAsync(externalId, cancellationToken).ConfigureAwait(false);
        if (metadata is null)
        {
            return false;
        }

        for (int hop = 0; hop < 3 && !string.IsNullOrWhiteSpace(metadata.MergedWithId) && metadata.MergedWithId != metadata.ExternalId; hop++)
        {
            var merged = await provider.GetAsync(metadata.MergedWithId!, cancellationToken).ConfigureAwait(false);
            if (merged is null)
            {
                break;
            }

            metadata = merged;
        }

        var existingLink = context.ExternalMediaIds
            .FirstOrDefault(e => e.SeriesId == seriesId && e.Provider == provider.ProviderKey);
        if (existingLink is null)
        {
            context.ExternalMediaIds.Add(new ExternalMediaId
            {
                SeriesId = seriesId,
                Provider = provider.ProviderKey,
                ExternalId = metadata.ExternalId,
                Url = metadata.Url,
                LastFetchedAt = DateTime.UtcNow,
            });
        }
        else
        {
            existingLink.ExternalId = metadata.ExternalId;
            existingLink.Url = metadata.Url;
            existingLink.LastFetchedAt = DateTime.UtcNow;
        }

        context.ExternalMetadataSnapshots.Add(new ExternalMetadataSnapshot
        {
            SeriesId = seriesId,
            Provider = provider.ProviderKey,
            ExternalId = metadata.ExternalId,
            RetrievedAt = DateTime.UtcNow,
            Payload = JsonSerializer.Serialize(metadata),
            SchemaVersion = "1",
        });

        UpgradeMatchingPlaceholderRelations(context, seriesId, provider.ProviderKey, metadata.ExternalId);
        UpsertCrossReferences(context, seriesId, metadata.CrossReferences);

        AddTitleIfNew(series, metadata.TitleNative, SeriesTitleType.Native);
        AddTitleIfNew(series, metadata.TitleRomaji, SeriesTitleType.Romanized);
        AddTitleIfNew(series, metadata.TitleEnglish, SeriesTitleType.Localized);

        if (Manga.MangaProviderApply.IsLocalManga(series) && provider.ProviderKey != ExternalMetadataProvider.VerseDB)
        {
            var applied = Manga.MangaProviderApply.Apply(context, series, metadata, provider.ProviderKey, options);
            context.SaveChanges();
            foreach (int issueId in applied.CreditChangedIssueIds)
            {
                CreatorResolver.SyncFromIssue(context, issueId);
            }

            onApplied?.Invoke(applied);
        }
        else
        {
            bool reviewFirst = provider.ProviderKey == ExternalMetadataProvider.VerseDB;
            ProposeAndApply(context, series, MetadataProposalField.Summary, series.Summary, metadata.Description, provider.ProviderKey, reviewFirst);
            ProposeAndApply(context, series, MetadataProposalField.Status, series.Status.ToString(), NormalizedStatusOrNull(metadata.Status), provider.ProviderKey, reviewFirst);
            ProposeAndApply(context, series, MetadataProposalField.Genre, series.Genre, metadata.Genre, provider.ProviderKey, reviewFirst);
            ProposeAndApply(context, series, MetadataProposalField.Creator, series.Creator, metadata.Creator, provider.ProviderKey, reviewFirst);
            if (reviewFirst)
            {
                ProposeAndApply(context, series, MetadataProposalField.Publisher, series.Publisher, metadata.Publishers?.FirstOrDefault()?.Name, provider.ProviderKey, forceCandidate: true);
                ProposeAndApply(context, series, MetadataProposalField.Imprint, series.Imprint, metadata.Imprint, provider.ProviderKey, forceCandidate: true);
                ProposeAndApply(context, series, MetadataProposalField.Medium, series.Medium, metadata.Medium, provider.ProviderKey, forceCandidate: true);
                ProposeAndApply(context, series, MetadataProposalField.Format, series.Format, metadata.Format, provider.ProviderKey, forceCandidate: true);
                ProposeAndApply(context, series, MetadataProposalField.PublicationType, series.PublicationType, metadata.PublicationType, provider.ProviderKey, forceCandidate: true);
            }
            ExternalTagImportResolver.ApplyToSeries(context, series, metadata);
            context.SaveChanges();
        }

        return true;
    }

    private static string? NormalizedStatusOrNull(string? rawStatus)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            return null;
        }

        var normalized = SeriesStatusNormalizer.Normalize(rawStatus);
        return normalized == SeriesStatus.Unknown ? null : normalized.ToString();
    }

    private static void ProposeAndApply(
        PaperbunkrDbContext context, Series series, MetadataProposalField field, string? currentValue, string? providedValue, ExternalMetadataProvider providerKey, bool forceCandidate = false)
    {
        if (string.IsNullOrWhiteSpace(providedValue))
        {
            return;
        }

        string? lockKey = field switch
        {
            MetadataProposalField.Summary => Manga.MangaFieldLocks.SummaryKey,
            MetadataProposalField.Status => Manga.MangaFieldLocks.StatusKey,
            MetadataProposalField.Genre => Manga.MangaInheritedFields.Genre,
            _ => null,
        };
        if (forceCandidate || (lockKey is not null && Manga.MangaFieldLocks.IsLocked(series, lockKey)))
        {
            bool alreadyOffered = context.MetadataProposals.Any(p =>
                p.SeriesId == series.Id && p.Field == field && p.ProviderKey == providerKey && p.Status == MetadataProposalStatus.Pending && p.ProposedValue == providedValue);
            if (!alreadyOffered && !string.Equals(currentValue, providedValue, StringComparison.OrdinalIgnoreCase))
            {
                context.MetadataProposals.Add(new MetadataProposal
                {
                    SeriesId = series.Id,
                    Field = field,
                    CurrentValue = currentValue,
                    ProposedValue = providedValue,
                    Source = MetadataProposalSource.MetadataProvider,
                    ProviderKey = providerKey,
                    Confidence = 1.0m,
                    Status = MetadataProposalStatus.Pending,
                });
            }

            return;
        }

        context.MetadataProposals.Add(new MetadataProposal
        {
            SeriesId = series.Id,
            Field = field,
            CurrentValue = currentValue,
            ProposedValue = providedValue,
            Source = MetadataProposalSource.MetadataProvider,
            ProviderKey = providerKey,
            Confidence = 1.0m,
            Status = MetadataProposalStatus.Accepted,
            ResolvedAt = DateTime.UtcNow,
        });

        switch (field)
        {
            case MetadataProposalField.Summary:
                series.Summary = providedValue;
                break;
            case MetadataProposalField.Genre:
                series.Genre = providedValue;
                break;
            case MetadataProposalField.Status:
                series.Status = Enum.Parse<SeriesStatus>(providedValue);
                break;
            case MetadataProposalField.Creator:
                series.Creator = providedValue;
                break;
        }
    }

    private static void AddTitleIfNew(Series series, string? value, SeriesTitleType type)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        bool alreadyKnown = string.Equals(series.Name, value, StringComparison.OrdinalIgnoreCase)
            || series.Titles.Any(t => string.Equals(t.Value, value, StringComparison.OrdinalIgnoreCase));
        if (alreadyKnown)
        {
            return;
        }

        series.Titles.Add(new SeriesTitle { SeriesId = series.Id, Value = value, Type = type });
    }

    private static void UpgradeMatchingPlaceholderRelations(PaperbunkrDbContext context, int seriesId, ExternalMetadataProvider provider, string justLinkedExternalId)
    {
        var placeholders = context.ExternalMediaRelations
            .Where(r => r.Provider == provider && r.TargetExternalId == justLinkedExternalId)
            .ToList();

        foreach (var placeholder in placeholders)
        {
            context.MediaRelations.Add(new MediaRelation
            {
                SourceSeriesId = placeholder.SourceSeriesId,
                TargetSeriesId = seriesId,
                RelationType = placeholder.RelationType,
            });
            context.ExternalMediaRelations.Remove(placeholder);
        }
    }

    private static void UpsertCrossReferences(PaperbunkrDbContext context, int seriesId, IReadOnlyList<(ExternalMetadataProvider Provider, string ExternalId)>? crossReferences)
    {
        if (crossReferences is null)
        {
            return;
        }

        foreach (var (crossProvider, crossExternalId) in crossReferences)
        {
            bool alreadyLinked = context.ExternalMediaIds.Any(e => e.SeriesId == seriesId && e.Provider == crossProvider);
            if (alreadyLinked)
            {
                continue;
            }

            context.ExternalMediaIds.Add(new ExternalMediaId
            {
                SeriesId = seriesId,
                Provider = crossProvider,
                ExternalId = crossExternalId,
                Url = null,
                LastFetchedAt = null,
            });
        }
    }

    public static async Task RefreshRelationsAsync(
        IMetadataProvider provider, PaperbunkrDbContext context, int seriesId, string externalId, CancellationToken cancellationToken, Manga.MangaApplyOptions? options = null)
    {
        if (provider is not IRelationsProvider relationsProvider)
        {
            return;
        }

        var relations = await relationsProvider.GetRelationsAsync(externalId, cancellationToken).ConfigureAwait(false);
        foreach (var relation in relations)
        {
            var existingLink = context.ExternalMediaIds
                .FirstOrDefault(e => e.Provider == provider.ProviderKey && e.ExternalId == relation.TargetExternalId);

            bool alreadyKnown = existingLink is not null
                ? context.MediaRelations.Any(m => m.SourceSeriesId == seriesId && m.TargetSeriesId == existingLink.SeriesId)
                : context.ExternalMediaRelations.Any(r => r.SourceSeriesId == seriesId && r.Provider == provider.ProviderKey && r.TargetExternalId == relation.TargetExternalId);
            if (alreadyKnown)
            {
                continue;
            }

            if (existingLink is not null)
            {
                context.MediaRelations.Add(new MediaRelation
                {
                    SourceSeriesId = seriesId,
                    TargetSeriesId = existingLink.SeriesId,
                    RelationType = relation.Type,
                });
            }
            else
            {
                context.ExternalMediaRelations.Add(new ExternalMediaRelation
                {
                    SourceSeriesId = seriesId,
                    Provider = provider.ProviderKey,
                    TargetExternalId = relation.TargetExternalId,
                    TargetTitle = relation.TargetTitle,
                    TargetUrl = relation.TargetUrl,
                    RelationType = relation.Type,
                });
            }
        }

        context.SaveChanges();
    }
}
