using Android.Content;
using Avalonia.Platform.Storage;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Source;
using Paperbunkr.Mobile.Services;
using AndroidUri = Android.Net.Uri;

namespace Paperbunkr.Mobile.Android.Storage;

/// <summary>
/// Android storage for the library (plan Step 5).
/// <list type="bullet">
/// <item>Picking: Avalonia's <see cref="IStorageProvider.OpenFilePickerAsync"/>, which on Android is <c>ACTION_OPEN_DOCUMENT</c>
/// (no storage permission needed).</item>
/// <item>Keeping access: <c>TakePersistableUriPermission(uri, FLAG_GRANT_READ_URI_PERMISSION)</c>, taken here rather than through
/// Avalonia's <c>SaveBookmarkAsync</c>, which asks for read <b>and write</b> (Avalonia 12.1.1 <c>AndroidStorageItem.cs</c>): this
/// app never writes to a comic, and a provider that only grants read would make that call fail. The stored reference is the
/// URI string.</item>
/// <item>Reopening: the URI must still be among <see cref="ContentResolver.PersistedUriPermissions"/>; otherwise it is reported as
/// lost access (rule 4) instead of failing obscurely later.</item>
/// </list>
/// Android caps persisted grants per app (128 before Android 11, 512 from it); the library releases them on remove and on duplicates.
/// </summary>
public sealed class AndroidPlatformStorage : IPlatformStorage
{
    private static readonly FilePickerFileType ComicArchives = new("Comic archives (CBZ)")
    {
        Patterns = new[] { "*.cbz", "*.zip" },
        // Android filters by MIME type only. Many providers report a .cbz as application/octet-stream, so that is included;
        // whatever is picked is validated by content anyway.
        MimeTypes = new[] { "application/vnd.comicbook+zip", "application/x-cbz", "application/zip", "application/x-zip-compressed", "application/octet-stream" },
    };

    private readonly Context context;
    private readonly Func<IStorageProvider?> storageProvider;

    public AndroidPlatformStorage(Context context, Func<IStorageProvider?> storageProvider)
    {
        this.context = context ?? throw new ArgumentNullException(nameof(context));
        this.storageProvider = storageProvider ?? throw new ArgumentNullException(nameof(storageProvider));
        Paths = new LibraryPaths(
            context.FilesDir?.AbsolutePath ?? throw new InvalidOperationException("No app files directory."),
            context.CacheDir?.AbsolutePath ?? throw new InvalidOperationException("No app cache directory."));
    }

    public LibraryPaths Paths { get; }

    private ContentResolver Resolver => context.ContentResolver ?? throw new InvalidOperationException("No content resolver.");

    public async Task<IComicSource?> PickComicAsync(CancellationToken cancellationToken = default)
    {
        var provider = storageProvider() ?? throw new InvalidOperationException("The file picker isn't available yet.");
        var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Add a comic",
            AllowMultiple = false,
            FileTypeFilter = new[] { ComicArchives },
        });
        if (files.Count == 0)
            return null;
        using var file = files[0];
        var uri = AndroidUri.Parse(file.Path.OriginalString)
            ?? throw new ComicSourceAccessException("The picker returned a file without an address.");
        return ContentUriComicSource.Query(Resolver, uri);
    }

    public Task<string> TakeAsync(IComicSource picked, CancellationToken cancellationToken = default)
    {
        var source = picked as ContentUriComicSource
            ?? throw new ArgumentException("Not a file from this device's picker.", nameof(picked));
        try
        {
            Resolver.TakePersistableUriPermission(source.Uri, ActivityFlags.GrantReadUriPermission);
        }
        catch (Java.Lang.SecurityException ex)
        {
            throw new AccessGrantException("Couldn't keep access to this file. Android may have reached its limit of saved files for this app.", ex);
        }
        return Task.FromResult(source.Uri.ToString() ?? throw new AccessGrantException("The file has no address."));
    }

    public Task<IComicSource> ResolveAsync(string reference, CancellationToken cancellationToken = default)
    {
        var uri = AndroidUri.Parse(reference) ?? throw new ComicSourceAccessException("The saved address of this file is invalid.");
        if (!HasPersistedRead(uri))
            throw new ComicSourceAccessException("Paperbunkr no longer has permission to read this file.");
        return Task.FromResult<IComicSource>(ContentUriComicSource.Query(Resolver, uri));
    }

    public Task ReleaseAsync(string reference, CancellationToken cancellationToken = default)
    {
        var uri = AndroidUri.Parse(reference);
        if (uri is not null && HasPersistedRead(uri))
        {
            try
            {
                Resolver.ReleasePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
            }
            catch (Java.Lang.SecurityException)
            {
                // Already gone: nothing to give back.
            }
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<string>> ListHeldAsync(CancellationToken cancellationToken = default)
    {
        var held = new List<string>();
        foreach (var permission in Resolver.PersistedUriPermissions)
        {
            if (permission.IsReadPermission && permission.Uri?.ToString() is { } uri)
                held.Add(uri);
        }
        return Task.FromResult<IReadOnlyCollection<string>>(held);
    }

    private bool HasPersistedRead(AndroidUri uri)
    {
        string? target = uri.ToString();
        foreach (var permission in Resolver.PersistedUriPermissions)
        {
            if (permission.IsReadPermission && permission.Uri?.ToString() == target)
                return true;
        }
        return false;
    }
}
