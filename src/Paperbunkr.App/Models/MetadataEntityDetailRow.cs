namespace Paperbunkr.App.Models;

public sealed record MetadataEntityAppearanceRow(int SeriesId, string SeriesName, int IssueId, string IssueLabel, string? Role);

public sealed record MetadataEntitySeriesRow(int SeriesId, string SeriesName);
