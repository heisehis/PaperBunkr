namespace Paperbunkr.Data.Entities;

public enum EmbeddedSyncState
{
    None,

    Synced,

    RetryScheduled,

    NeedsAttention,

    SkippedReadOnly,

    UnsupportedFormat,

    SkippedMissingFile,

    ConflictExternalModification,
}
