namespace Paperbunkr.Data.Entities;

public class DismissedRecommendation
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public DateTime DismissedUtc { get; set; }
}
