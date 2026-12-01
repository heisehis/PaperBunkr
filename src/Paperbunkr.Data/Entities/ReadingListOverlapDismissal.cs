namespace Paperbunkr.Data.Entities;

public class ReadingListOverlapDismissal
{
    public int Id { get; set; }

    public int ListAId { get; set; }

    public int ListBId { get; set; }

    public DateTime CreatedAt { get; set; }
}
