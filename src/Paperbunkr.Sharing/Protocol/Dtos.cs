namespace Paperbunkr.Sharing.Protocol;

public sealed record HelloResponse(int ProtocolVersion, string InstanceId, string DisplayName, bool RequiresPassword);

public sealed record SessionRequest(string Password);

public sealed record SessionResponse(string Token, DateTimeOffset ExpiresAt);

public sealed record ErrorResponse(string Error);

public sealed record SharedListDto(int Id, string Name, string Kind);

public sealed record IssueTagDto(string Field, string Category, string Weight, string Value);

public sealed record CatalogSeriesDto(
    int Id,
    string Name,
    string? SortName,
    string ContentType,
    string ReadingMode,
    string Status,
    string? Publisher,
    string? Genre,
    string? Summary,
    string? Creator);

public sealed record CatalogIssueDto(
    int Id,
    int SeriesId,
    string? Title,
    string? Number,
    int? Count,
    string? Volume,
    string? AlternateSeries,
    string? AlternateNumber,
    int? AlternateCount,
    string? StoryArc,
    string? StoryArcNumber,
    string? SeriesGroup,
    bool? IsFinalIssue,
    string? Summary,
    int? Year,
    int? Month,
    int? Day,
    string? Writer,
    string? Penciller,
    string? Inker,
    string? Colorist,
    string? Letterer,
    string? CoverArtist,
    string? Editor,
    string? Translator,
    string? Publisher,
    string? Imprint,
    string? Web,
    int? PageCount,
    string? LanguageISO,
    string? Format,
    string? AgeRating,
    string? Characters,
    string? Teams,
    string? Locations,
    string? MainCharacterOrTeam,
    float? CommunityRating,
    string? ISBN,
    string ColorMode,
    DateTime? ReleasedTime,
    double? CoverAspectRatio,
    IReadOnlyList<IssueTagDto> Tags,
    string? ContentStamp = null);

public sealed record CatalogPage(
    string CatalogVersion,
    IReadOnlyList<CatalogSeriesDto> Series,
    IReadOnlyList<CatalogIssueDto> Issues,
    string? NextCursor);

public sealed record PageInfoDto(int Index, int? Width, int? Height, string? Type);

public sealed record PagesResponse(int PageCount, IReadOnlyList<PageInfoDto> Pages);
