namespace Paperbunkr.Mobile.Core.Source;

/// <summary>
/// A comic file the app can read, without assuming it is a filesystem path: on Android it is a <c>content://</c> document
/// behind a persisted URI grant. Implemented by the platform layer (Avalonia <c>IStorageFile</c> / Android head) and faked
/// in tests.
/// </summary>
public interface IComicSource
{
    /// <summary>Name to show (the provider's display name). Not an identity.</summary>
    string DisplayName { get; }

    /// <summary>Size in bytes, when the provider reports it.</summary>
    long? Size { get; }

    /// <summary>Last-modified time, when the provider reports it.</summary>
    DateTimeOffset? LastModified { get; }

    /// <summary>Opens the file for reading. The stream may not be seekable (cloud providers can return pipes); callers go
    /// through <see cref="SeekableStreamAdapter"/>. Implementations open read-only and never write to the source.</summary>
    /// <exception cref="ComicSourceAccessException">Access is gone (permission revoked, file moved or deleted).</exception>
    Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>The platform could not open a source it used to be able to open: maps to
/// <see cref="Archive.ArchiveError.AccessLost"/>. Platform code wraps <c>SecurityException</c>,
/// <c>FileNotFoundException</c>, <c>UnauthorizedAccessException</c> and a bookmark that no longer resolves in this.</summary>
public sealed class ComicSourceAccessException : Exception
{
    public ComicSourceAccessException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
