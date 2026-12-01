using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Core.Library;

public interface IAccessGrants
{
    Task<string> TakeAsync(IComicSource picked, CancellationToken cancellationToken = default);

    Task<IComicSource> ResolveAsync(string reference, CancellationToken cancellationToken = default);

    Task ReleaseAsync(string reference, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<string>> ListHeldAsync(CancellationToken cancellationToken = default);
}

public sealed class AccessGrantException : Exception
{
    public AccessGrantException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
