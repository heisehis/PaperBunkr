using Android.Content;
using Android.Provider;
using Microsoft.Win32.SafeHandles;
using Paperbunkr.Mobile.Core.Source;
using AndroidUri = Android.Net.Uri;

namespace Paperbunkr.Mobile.Android.Storage;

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
    public static bool IsAccessFailure(Exception ex) =>
        ex is Java.Lang.SecurityException or Java.IO.FileNotFoundException or Java.Lang.IllegalArgumentException
            or Java.Lang.IllegalStateException or UnauthorizedAccessException or FileNotFoundException or IOException;
}
