using Microsoft.Data.Sqlite;

namespace Paperbunkr.Mobile.Core.Data;

/// <summary>
/// Hand-written, forward-only schema migrations (design §6). Each version runs in its own transaction together with the
/// <c>PRAGMA user_version</c> bump, so a failed migration leaves the previous version intact.
/// <para>v1 tables. <c>Comics</c>: every foundation <c>CatalogEntry</c> field plus the slice-1 columns; indexed for the identity
/// rules (same reference, same fingerprint) and for Home's recent queries. <c>ReadingEvents</c>: the desktop
/// <c>ReadingEvent</c> shape (<c>src/Paperbunkr.Data/Entities/ReadingEvent.cs</c>): <c>ItemType</c> is the desktop's int enum
/// (Comic = 0, Novel = 1); <c>PagesRead</c>/<c>ActiveSeconds</c> are nullable because the desktop recorder finds "the latest
/// Opened row with no PagesRead yet" by that null. Deviation: <c>ItemId</c> is the mobile comic's GUID, not the desktop's int.</para>
/// </summary>
public static class Migrations
{
    public const int CurrentVersion = 1;

    internal static void Apply(SqliteConnection connection, int currentVersion)
    {
        if (currentVersion > CurrentVersion)
            throw new InvalidDataException($"Database version {currentVersion} is newer than supported version {CurrentVersion}.");
        for (int version = currentVersion + 1; version <= CurrentVersion; version++)
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = version switch
            {
                1 => InitialSchema,
                _ => throw new InvalidOperationException($"No migration is defined for schema version {version}.")
            };
            command.ExecuteNonQuery();
            using var setVersion = connection.CreateCommand();
            setVersion.Transaction = transaction;
            setVersion.CommandText = $"PRAGMA user_version={version};";
            setVersion.ExecuteNonQuery();
            transaction.Commit();
        }
    }

    private const string InitialSchema = """
        CREATE TABLE Series (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            NormalizedKey TEXT NOT NULL,
            Publisher TEXT NULL,
            Year INTEGER NULL
        );
        CREATE UNIQUE INDEX IX_Series_NormalizedKey ON Series(NormalizedKey COLLATE NOCASE);

        CREATE TABLE Folders (
            Id TEXT NOT NULL PRIMARY KEY,
            Bookmark TEXT NOT NULL,
            DisplayName TEXT NOT NULL,
            LastScanUtc TEXT NULL,
            InaccessibleReason TEXT NULL
        );

        CREATE TABLE Comics (
            Id TEXT NOT NULL PRIMARY KEY,
            SourceReference TEXT NOT NULL,
            SourceDisplayName TEXT NOT NULL,
            SourceSize INTEGER NULL,
            SourceModifiedUtc TEXT NULL,
            FingerprintSize INTEGER NOT NULL,
            FingerprintSha256 TEXT NOT NULL,
            PageCount INTEGER NOT NULL,
            Manga INTEGER NOT NULL,
            Series TEXT NOT NULL,
            Number TEXT NOT NULL,
            Title TEXT NOT NULL,
            CurrentPage INTEGER NOT NULL,
            LastPageRead INTEGER NOT NULL,
            DirectionOverride INTEGER NULL,
            InaccessibleReason TEXT NULL,
            InaccessibleSinceUtc TEXT NULL,
            AddedTimeUtc TEXT NOT NULL,
            SeriesId TEXT NULL REFERENCES Series(Id) ON DELETE SET NULL,
            FolderId TEXT NULL REFERENCES Folders(Id) ON DELETE SET NULL,
            Volume INTEGER NULL,
            Year INTEGER NULL,
            Publisher TEXT NULL,
            Format TEXT NULL,
            FitOverride INTEGER NULL,
            LastReadTimeUtc TEXT NULL
        );
        CREATE INDEX IX_Comics_SourceReference ON Comics(SourceReference);
        CREATE INDEX IX_Comics_Fingerprint ON Comics(FingerprintSize, FingerprintSha256);
        CREATE INDEX IX_Comics_SeriesId ON Comics(SeriesId);
        CREATE INDEX IX_Comics_FolderId ON Comics(FolderId);
        CREATE INDEX IX_Comics_AddedTimeUtc ON Comics(AddedTimeUtc);
        CREATE INDEX IX_Comics_LastReadTimeUtc ON Comics(LastReadTimeUtc);

        CREATE TABLE Lists (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            Kind INTEGER NOT NULL,
            CreatedUtc TEXT NOT NULL,
            SortOrder INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE ListItems (
            Id TEXT NOT NULL PRIMARY KEY,
            ListId TEXT NOT NULL REFERENCES Lists(Id) ON DELETE CASCADE,
            ComicId TEXT NULL REFERENCES Comics(Id) ON DELETE SET NULL,
            Position INTEGER NOT NULL,
            Series TEXT NOT NULL,
            Number TEXT NOT NULL,
            Volume INTEGER NULL,
            Year INTEGER NULL,
            Format TEXT NULL,
            ProviderIdsJson TEXT NULL
        );
        CREATE INDEX IX_ListItems_ListId_Position ON ListItems(ListId, Position);

        CREATE TABLE ReadingEvents (
            Id TEXT NOT NULL PRIMARY KEY,
            ItemType INTEGER NOT NULL,
            ItemId TEXT NOT NULL,
            Kind INTEGER NOT NULL,
            TimestampUtc TEXT NOT NULL,
            PagesRead INTEGER NULL,
            ActiveSeconds INTEGER NULL,
            SeriesId TEXT NULL,
            Publisher TEXT NULL,
            PrimaryGenre TEXT NULL,
            SeriesTitle TEXT NULL,
            ItemLabel TEXT NULL,
            HiddenFromHistory INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX IX_ReadingEvents_TimestampUtc ON ReadingEvents(TimestampUtc);
        CREATE INDEX IX_ReadingEvents_ItemId ON ReadingEvents(ItemId);

        CREATE TABLE Settings (
            Key TEXT NOT NULL PRIMARY KEY,
            Value TEXT NOT NULL
        );
        """;
}
