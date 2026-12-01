using Android.Content;
using Android.Provider;
using Microsoft.Win32.SafeHandles;
using Paperbunkr.Mobile.Core.Source;
using AndroidUri = Android.Net.Uri;

namespace Paperbunkr.Mobile.Android.Storage;

/// <summary>
/// A comic behind a <c>content://</c> URI. Opens it read-only through <see cref="ContentResolver.OpenFileDescriptor(AndroidUri, string)"/>
/// with mode <c>"r"</c>, which gives a real file descriptor and so a <b>seekable</b> <see cref="FileStream"/> for local documents
/// (Avalonia's own <c>OpenReadAsync</c> uses <c>OpenInputStream</c>, which is never seekable and would force a temp copy of
/// every comic). Providers that hand back a pipe give a non-seekable stream; the library's temp-copy path handles those.
/// </summary>
internal sealed class ContentUriComicSource : IComicSource
{
    private readonly ContentResolver resolver;

    private ContentUriComicSource(ContentResolver resolver, AndroidUri uri, string displayName, long? size, DateTimeOffset? lastModified)
    {
        this.resolver = resolver;
        Uri = uri;
        DisplayName = displayName;
        Size = size;
        LastModified = lastModified;
    }

    public AndroidUri Uri { get; }

    public string DisplayName { get; }

    public long? Size { get; }

    public DateTimeOffset? LastModified { get; }

    /// <summary>Reads the provider's display name, size and last-modified columns (each may be missing).</summary>
    /// <exception cref="ComicSourceAccessException">The provider refuses or no longer knows the document.</exception>
    public static ContentUriComicSource Query(ContentResolver resolver, AndroidUri uri)
    {
        string displayName = uri.LastPathSegment ?? uri.ToString() ?? "comic";
        long? size = null;
        DateTimeOffset? lastModified = null;
        try
        {
            using var cursor = resolver.Query(uri, new[] { IOpenableColumns.DisplayName, IOpenableColumns.Size, DocumentsContract.Document.ColumnLastModified },
                null, null, null);
            if (cursor is not null && cursor.MoveToFirst())
            {
                int nameIndex = cursor.GetColumnIndex(IOpenableColumns.DisplayName);
                if (nameIndex >= 0 && !cursor.IsNull(nameIndex))
                    displayName = cursor.GetString(nameIndex) ?? displayName;
                int sizeIndex = cursor.GetColumnIndex(IOpenableColumns.Size);
                if (sizeIndex >= 0 && !cursor.IsNull(sizeIndex))
                    size = cursor.GetLong(sizeIndex);
                int modifiedIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnLastModified);
                if (modifiedIndex >= 0 && !cursor.IsNull(modifiedIndex) && cursor.GetLong(modifiedIndex) > 0)
                    lastModified = DateTimeOffset.FromUnixTimeMilliseconds(cursor.GetLong(modifiedIndex));
            }
        }
        catch (Exception ex) when (AndroidAccess.IsAccessFailure(ex))
        {
            throw new ComicSourceAccessException("This file can't be reached any more.", ex);
        }
        return new ContentUriComicSource(resolver, uri, displayName, size, lastModified);
    }

    public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var pfd = resolver.OpenFileDescriptor(Uri, "r")
                ?? throw new ComicSourceAccessException("The provider returned nothing for this file.");
            // DetachFd hands ownership of the descriptor to the SafeFileHandle, so disposing the stream closes it.
            var handle = new SafeFileHandle(pfd.DetachFd(), ownsHandle: true);
            return Task.FromResult<Stream>(new FileStream(handle, FileAccess.Read, bufferSize: 81920));
        }
        catch (Exception ex) when (AndroidAccess.IsAccessFailure(ex))
        {
            throw new ComicSourceAccessException("This file can't be opened any more.", ex);
        }
    }
}

internal static class AndroidAccess
{
    /// <summary>The ways Android reports "you can't read that document": permission gone, document deleted or moved,
    /// provider uninstalled.</summary>
    public static bool IsAccessFailure(Exception ex) =>
        ex is Java.Lang.SecurityException or Java.IO.FileNotFoundException or Java.Lang.IllegalArgumentException
            or Java.Lang.IllegalStateException or UnauthorizedAccessException or FileNotFoundException or IOException;
}
