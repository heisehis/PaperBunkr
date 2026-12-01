namespace Paperbunkr.Daemon.Indexers;

public sealed class ReleaseSearcher(IIndexerClient client, ScoringOptions options, Services.BlocklistSnapshot? blocklist = null)
{
    public async Task<IReadOnlyList<ScoredRelease>> SearchAsync(IndexerQuery query, CancellationToken cancellationToken)
    {
        foreach (var pass in QueryBuilder.Build(query))
        {
            var accepted = new Dictionary<string, ScoredRelease>(StringComparer.Ordinal);

            foreach (var text in pass.Queries)
            {
                var raw = await client.SearchAsync(text, cancellationToken).ConfigureAwait(false);

                foreach (var release in raw)
                {
                    if (blocklist?.IsBlocked(release) == true)
                    {
                        continue;
                    }

                    var scored = ReleaseEvaluator.Evaluate(release, query, options);
                    if (scored is null)
                    {
                        continue;
                    }

                    var key = release.Guid ?? release.DownloadUrl;
                    if (!accepted.TryGetValue(key, out var existing) || scored.Score > existing.Score)
                    {
                        accepted[key] = scored;
                    }
                }

                if (accepted.Count > 0)
                {
                    break;
                }
            }

            if (accepted.Count > 0)
            {
                return accepted.Values.OrderByDescending(r => r.Score).ToList();
            }
        }

        return Array.Empty<ScoredRelease>();
    }
}
