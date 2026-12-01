using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Services;

/// <summary>
/// What the shell needs from the platform's storage: the document picker, persisted access grants (<see cref="IAccessGrants"/>),
/// and the app-private directories. Implemented in Step 5 on Avalonia's <c>IStorageProvider</c> (or Android's
/// <c>ACTION_OPEN_DOCUMENT</c> if Avalonia's bookmarks turn out not to be persistable grants); faked in tests.
/// </summary>
public interface IPlatformStorage : IAccessGrants
{
    /// <summary>Shows the system document picker for one comic. Filters to .cbz/.zip where the provider allows it, but any file
    /// the user picks is accepted and validated by content (many providers report CBZ as application/octet-stream).
    /// Returns null if the user cancels.</summary>
    Task<IComicSource?> PickComicAsync(CancellationToken cancellationToken = default);

    /// <summary>The app's private files directory (catalog.json) and cache directory (thumbnails, temp copies).</summary>
    LibraryPaths Paths { get; }
}
