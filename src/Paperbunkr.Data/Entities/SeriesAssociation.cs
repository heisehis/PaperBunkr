namespace Paperbunkr.Data.Entities;

public class SeriesAssociation
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public ComicProvider Provider { get; set; }

    public string ExternalSeriesId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int? ComicVineSeriesId { get; set; }

    public int? GcdSeriesId { get; set; }

    public DateTime? IdsCheckedUtc { get; set; }
}
