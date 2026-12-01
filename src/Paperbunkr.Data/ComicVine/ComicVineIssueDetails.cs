namespace Paperbunkr.Data.ComicVine;

public sealed record ComicVineDatePart(int? Year, int? Month, int? Day);

public sealed record ComicVineCredit(string Name, string? Field, int? CreatorExternalId = null, int? RoleExternalId = null);

public sealed record ComicVineIdName(int? ExternalId, string Name);

public sealed record ComicVineVariantCover(string? Name, string ImageUrl);

public sealed record ComicVineIssueDetails(
    int Id,
    int VolumeId,
    string? VolumeName,
    string? IssueNumber,
    string? Title,
    string? SiteDetailUrl,
    ComicVineDatePart PublishedDate,
    ComicVineDatePart ReleasedDate,
    string? Summary,
    IReadOnlyList<ComicVineIdName> StoryArcs,
    IReadOnlyList<ComicVineIdName> Characters,
    IReadOnlyList<ComicVineIdName> Teams,
    IReadOnlyList<ComicVineIdName> Locations,
    IReadOnlyList<ComicVineCredit> Credits,
    IReadOnlyList<ComicVineIdName>? Universes = null,
    string? AgeRating = null,
    string? Isbn = null,
    string? Upc = null,
    IReadOnlyList<string>? Genres = null,
    double? AverageRating = null,
    int? RatingCount = null,
    string? Imprint = null,
    IReadOnlyList<ComicVineVariantCover>? Variants = null,
    int? GcdId = null)
{
    public IReadOnlyList<ComicVineIdName> Universes { get; init; } = Universes ?? Array.Empty<ComicVineIdName>();

    public IReadOnlyList<string> Genres { get; init; } = Genres ?? Array.Empty<string>();

    public IReadOnlyList<ComicVineVariantCover> Variants { get; init; } = Variants ?? Array.Empty<ComicVineVariantCover>();

    public IReadOnlyList<string> AlternateCoverUrls { get; init; } = Array.Empty<string>();

    public IReadOnlyList<string> Concepts { get; init; } = Array.Empty<string>();

    public int? ComicVineId { get; init; }

    public string? SeriesSortName { get; init; }
}

public interface IComicVineIssueDetailsSource
{
    Task<ComicVineIssueDetails?> GetIssueDetailsAsync(int issueId, CancellationToken cancellationToken);
}
