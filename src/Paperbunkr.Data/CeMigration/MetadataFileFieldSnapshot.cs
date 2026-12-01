using System;
using System.Text;
using cYo.Projects.ComicRack.Engine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.CeMigration;

public sealed record MetadataFileFieldSnapshot(string ComicInfoContent, string SidecarContent, string MetronInfoContent)
{
    public static MetadataFileFieldSnapshot Capture(Issue issue)
    {
        var info = new ComicInfo();
        IssueToComicInfoMapper.Apply(issue, info);

        var metron = new MetronInfo();
        IssueToMetronInfoMapper.Apply(issue, metron, MetronIdContext.Empty);

        return new MetadataFileFieldSnapshot(
            ComicInfoContent: Encoding.UTF8.GetString(info.ToArray()),
            SidecarContent: PaperbunkrSidecar.FromIssue(issue).ToCanonicalString(),
            MetronInfoContent: Encoding.UTF8.GetString(metron.ToArray()));
    }

    public static bool Differ(MetadataFileFieldSnapshot before, MetadataFileFieldSnapshot after) =>
        !string.Equals(before.ComicInfoContent, after.ComicInfoContent, StringComparison.Ordinal)
        || !string.Equals(before.SidecarContent, after.SidecarContent, StringComparison.Ordinal)
        || !string.Equals(before.MetronInfoContent, after.MetronInfoContent, StringComparison.Ordinal);
}
