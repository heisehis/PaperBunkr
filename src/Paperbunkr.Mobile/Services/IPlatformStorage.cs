using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Services;

public interface IPlatformStorage : IAccessGrants
{
    Task<IComicSource?> PickComicAsync(CancellationToken cancellationToken = default);

    LibraryPaths Paths { get; }
}
