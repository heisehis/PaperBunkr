namespace Paperbunkr.Data.Entities;

public class SeriesTitle
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public string Value { get; set; } = string.Empty;

    public SeriesTitleType Type { get; set; }
}
