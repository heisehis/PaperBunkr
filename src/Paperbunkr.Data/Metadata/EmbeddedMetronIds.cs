using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using cYo.Projects.ComicRack.Engine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record EmbeddedMetronIds(
    IReadOnlyDictionary<ComicProvider, int> IssueIds,
    int? GcdIssueId,
    ComicProvider? Primary,
    int? PrimarySeriesId,
    string? SeriesName)
{
    public static EmbeddedMetronIds? TryRead(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                string entryPath = Path.Combine(path, "MetronInfo.xml");
                if (!File.Exists(entryPath))
                {
                    return null;
                }

                using var file = File.OpenRead(entryPath);
                return FromDocument(MetronInfo.TryRead(file));
            }

            if (!Path.GetExtension(path).Equals(".cbz", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            {
                return null;
            }

            using var zip = ZipFile.OpenRead(path);
            var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, "MetronInfo.xml", StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return null;
            }

            using var stream = entry.Open();
            return FromDocument(MetronInfo.TryRead(stream));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    public static EmbeddedMetronIds? FromDocument(MetronInfo? document)
    {
        if (document is null)
        {
            return null;
        }

        var issueIds = new Dictionary<ComicProvider, int>();
        int? gcdIssueId = null;
        ComicProvider? primary = null;
        foreach (var id in document.Ids)
        {
            if (!int.TryParse(id.Value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value <= 0)
            {
                continue;
            }

            ComicProvider? provider = id.Source switch
            {
                InformationSource.Metron => ComicProvider.Metron,
                InformationSource.ComicVine => ComicProvider.ComicVine,
                _ => null,
            };

            if (provider is ComicProvider known)
            {
                issueIds.TryAdd(known, value);
                if (id.PrimarySpecified && id.Primary)
                {
                    primary ??= known;
                }
            }
            else if (id.Source == InformationSource.GrandComicsDatabase)
            {
                gcdIssueId ??= value;
            }
        }

        if (issueIds.Count == 0 && gcdIssueId is null)
        {
            return null;
        }

        int? seriesId = primary is not null
            && int.TryParse(document.Series?.Id?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) && parsed > 0
            ? parsed
            : null;

        return new EmbeddedMetronIds(issueIds, gcdIssueId, primary, seriesId, document.Series?.Name);
    }

    public void ApplyTo(PaperbunkrDbContext context, Issue issue)
    {
        foreach (var (provider, externalId) in IssueIds)
        {
            if (!HasLink(context, ComicMetadataEntityKind.Issue, issue.Id, provider))
            {
                ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Issue, provider, issue.Id, externalId);
            }
        }

        if (Primary is ComicProvider primary && PrimarySeriesId is int seriesId
            && context.Series.Where(s => s.Id == issue.SeriesId).Select(s => s.Name).FirstOrDefault() is { } seriesName
            && !string.IsNullOrWhiteSpace(SeriesName) && TitleNormalizer.NamesMatch(seriesName, SeriesName)
            && !HasLink(context, ComicMetadataEntityKind.Series, issue.SeriesId, primary))
        {
            ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Series, primary, issue.SeriesId, seriesId);
        }

        if (GcdIssueId is int gcdIssueId && issue.GcdIssueId is null)
        {
            issue.GcdIssueId = gcdIssueId;
            context.SaveChanges();
        }
    }

    private static bool HasLink(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int entityId, ComicProvider provider) =>
        context.ComicMetadataExternalIds.Any(e => e.EntityKind == kind && e.EntityId == entityId && e.Provider == provider);
}
