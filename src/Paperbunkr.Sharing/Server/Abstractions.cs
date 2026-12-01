using Paperbunkr.Sharing.Protocol;

namespace Paperbunkr.Sharing.Server;

public interface IShareCatalogSource
{
    Task<string> GetCatalogVersionAsync(CancellationToken cancellationToken);

    Task<CatalogPage> GetCatalogPageAsync(string? cursor, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<SharedListDto>> GetListsAsync(CancellationToken cancellationToken);

    Task<bool> IsIssueSharedAsync(int issueId, CancellationToken cancellationToken);
}

public sealed record PageContent(Stream Content, string ContentType);

public interface ISharePageSource
{
    Task<PagesResponse?> GetPagesAsync(int issueId, CancellationToken cancellationToken);

    Task<PageContent?> GetPageAsync(int issueId, int pageIndex, int? maxWidth, CancellationToken cancellationToken);

    Task<PageContent?> GetCoverAsync(int issueId, int? maxWidth, CancellationToken cancellationToken);
}
