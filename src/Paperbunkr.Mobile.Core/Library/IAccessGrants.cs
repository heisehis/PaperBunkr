using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Core.Library;

/// <summary>
/// Persisted access to user-picked files. On Android this is a persisted URI grant (Avalonia <c>SaveBookmarkAsync</c> or
/// <c>TakePersistableUriPermission</c>); Android caps how many an app may hold (128 before Android 11, 512 from it), so
/// grants are released when an entry is removed or turns out to be a duplicate.
/// </summary>
public interface IAccessGrants
{
    /// <summary>Keeps access to a just-picked file across restarts and returns the reference to store. Picking the same
    /// document again returns the same reference.</summary>
    /// <exception cref="AccessGrantException">The platform refused (for example the grant cap was reached).</exception>
    Task<string> TakeAsync(IComicSource picked, CancellationToken cancellationToken = default);

    /// <summary>Reopens a stored reference.</summary>
    /// <exception cref="ComicSourceAccessException">The reference no longer resolves.</exception>
    Task<IComicSource> ResolveAsync(string reference, CancellationToken cancellationToken = default);

    /// <summary>Gives a grant back. Never touches the file itself.</summary>
    Task ReleaseAsync(string reference, CancellationToken cancellationToken = default);

    /// <summary>Every persisted grant this app currently holds (the references <see cref="TakeAsync"/> returned). Used at startup
    /// to give back grants no library entry uses, e.g. after the app was killed between taking a grant and saving the catalog.</summary>
    Task<IReadOnlyCollection<string>> ListHeldAsync(CancellationToken cancellationToken = default);
}

/// <summary>The platform wouldn't keep access to a picked file: recoverable, nothing is added.</summary>
public sealed class AccessGrantException : Exception
{
    public AccessGrantException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
