using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services;

public sealed record ChangelogRow(ChangelogEntry Entry, bool IsCurrent, bool StartExpanded, IReadOnlyList<ChangelogBodyGroup> Groups)
{
    public static ChangelogRow For(ChangelogEntry entry, bool isCurrent, bool startExpanded)
        => new(entry, isCurrent, startExpanded, ChangelogBodyFormatter.Format(entry.Body));
}

public static class ChangelogSelection
{
    public static IReadOnlyList<ChangelogEntry> Visible(IReadOnlyList<ChangelogEntry> entries)
        => entries.Where(e => !string.IsNullOrWhiteSpace(e.Body)).ToList();

    public static ChangelogEntry? Current(IReadOnlyList<ChangelogEntry> entries, Version running)
        => entries.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e.Body)
            && ReleaseVersion.TryParseHeading(e.Version, out var v)
            && !ReleaseVersion.IsNewerThan(v, running));

    public static IReadOnlyList<ChangelogRow> BuildRows(IReadOnlyList<ChangelogEntry> entries, Version running)
    {
        var current = Current(entries, running);
        return Visible(entries)
            .Select(e => ChangelogRow.For(e, isCurrent: ReferenceEquals(e, current), startExpanded: ReferenceEquals(e, current)))
            .ToList();
    }
}
