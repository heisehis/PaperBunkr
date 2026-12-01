namespace Paperbunkr.Data.Entities;

public class LibrarySnapshot
{
    public int Id { get; set; }

    public DateOnly SnapshotDate { get; set; }

    public int TotalOwnedComics { get; set; }

    public int BacklogComics { get; set; }

    public int? TotalOwnedBooks { get; set; }

    public int? BacklogBooks { get; set; }
}
