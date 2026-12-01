namespace Paperbunkr.Data.Entities;

public class ContinuityFandomSuggestionDismissal
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public string FandomKey { get; set; } = string.Empty;

    public DateTime DismissedAt { get; set; } = DateTime.UtcNow;
}
