namespace Paperbunkr.Mobile.Core.Archive;

/// <summary>Why a comic, or one of its pages, could not be read. The UI maps each to its own message.</summary>
public enum ArchiveError
{
    /// <summary>The file isn't a zip at all (zero bytes, an image renamed to .cbz, ...).</summary>
    NotAnArchive,
    /// <summary>A valid zip with no supported page images.</summary>
    Empty,
    /// <summary>Starts like a zip but its directory can't be read (truncated, damaged).</summary>
    Corrupt,
    /// <summary>A page uses a zip compression method this reader can't decode (only Stored, Deflate, Deflate64).</summary>
    UnsupportedCompression,
    /// <summary>One page's data couldn't be read (damaged entry, encrypted entry, too large).</summary>
    EntryUnreadable,
    /// <summary>The app no longer has access to the file (moved, deleted, permission revoked).</summary>
    AccessLost,
    /// <summary>A non-seekable source needed a temporary copy and there wasn't room for it. Not in the plan's list; added
    /// because the temp-copy strategy (plan "Memory and streams") must fail with its own message.</summary>
    NotEnoughSpace,
}

public sealed class ArchiveException : Exception
{
    public ArchiveException(ArchiveError error, string message, Exception? inner = null)
        : base(message, inner)
    {
        Error = error;
    }

    public ArchiveError Error { get; }
}
