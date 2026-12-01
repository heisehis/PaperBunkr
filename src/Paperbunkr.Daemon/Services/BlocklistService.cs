using Paperbunkr.Daemon.Clients;
using Paperbunkr.Daemon.Indexers;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Daemon.Services;

public sealed class BlocklistSnapshot
{
    private readonly HashSet<string> _names;
    private readonly HashSet<string> _hashes;

    public BlocklistSnapshot(IEnumerable<string> names, IEnumerable<string> hashes)
    {
        _names = new HashSet<string>(names.Select(n => n.Trim()), StringComparer.OrdinalIgnoreCase);
        _hashes = new HashSet<string>(hashes, StringComparer.OrdinalIgnoreCase);
    }

    public static BlocklistSnapshot Empty { get; } = new(Array.Empty<string>(), Array.Empty<string>());

    public bool IsBlocked(IndexerRelease release) => IsBlocked(release.Title, release.DownloadUrl);

    public bool IsBlocked(string title, string? downloadUrl)
    {
        if (_names.Contains(title.Trim()))
        {
            return true;
        }

        var hash = downloadUrl is null ? null : TorrentHash.FromMagnet(downloadUrl);
        return hash is not null && _hashes.Contains(hash);
    }
}

public static class BlocklistService
{
    public static BlocklistSnapshot Load(PaperbunkrDbContext context)
    {
        var rows = context.ReleaseBlocklist.Select(b => new { b.ReleaseName, b.TorrentHash }).ToList();
        return new BlocklistSnapshot(
            rows.Select(r => r.ReleaseName),
            rows.Where(r => !string.IsNullOrEmpty(r.TorrentHash)).Select(r => r.TorrentHash!));
    }

    public static void Add(PaperbunkrDbContext context, string releaseName, string? torrentHash, BlocklistReason reason, string? detail = null)
    {
        var name = releaseName.Trim();
        var hash = string.IsNullOrWhiteSpace(torrentHash) ? null : torrentHash.Trim().ToLowerInvariant();

        var lowerName = name.ToLowerInvariant();
        bool exists = context.ReleaseBlocklist.Any(b =>
            (hash != null && b.TorrentHash == hash) || (hash == null && b.ReleaseName.ToLower() == lowerName && b.TorrentHash == null));
        if (exists)
        {
            return;
        }

        context.ReleaseBlocklist.Add(new ReleaseBlocklist
        {
            ReleaseName = name,
            TorrentHash = hash,
            Reason = reason,
            Detail = detail,
            CreatedAt = DateTime.UtcNow,
        });
        context.SaveChanges();
    }

    public static bool IsBlocked(PaperbunkrDbContext context, string title, string? downloadUrl) => Load(context).IsBlocked(title, downloadUrl);
}
