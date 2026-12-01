namespace Paperbunkr.Mobile.Core.Archive;

public enum ArchiveError
{
    NotAnArchive,
    Empty,
    Corrupt,
    UnsupportedCompression,
    EntryUnreadable,
    AccessLost,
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
