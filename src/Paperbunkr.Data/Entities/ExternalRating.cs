namespace Paperbunkr.Data.Entities;

public class ExternalRating
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public ExternalMetadataProvider Provider { get; set; }

    public decimal Value { get; set; }

    public decimal Scale { get; set; }

    public int? VoteCount { get; set; }

    public DateTime RetrievedAt { get; set; }
}
