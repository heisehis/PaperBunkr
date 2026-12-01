namespace Paperbunkr.Data.Entities;

public enum EventOrderProvider
{
    Cbro = 0,

    MetronList = 1,
}

public class EventOrderEvidence
{
    public int Id { get; set; }

    public int StoryEventId { get; set; }

    public StoryEvent? StoryEvent { get; set; }

    public EventOrderProvider Provider { get; set; }

    public string? SourceId { get; set; }

    public string? SourceName { get; set; }

    public string? ListKey { get; set; }

    public int? Rank { get; set; }

    public int? SourceYear { get; set; }

    public string? PreviousName { get; set; }

    public string? NextName { get; set; }

    public List<EventOrderOverlapNote> CbroOverlapNotes { get; set; } = new();

    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;
}

public class EventOrderOverlapNote
{
    public int Id { get; set; }

    public int EventOrderEvidenceId { get; set; }

    public EventOrderEvidence? EventOrderEvidence { get; set; }

    public string OriginalText { get; set; } = string.Empty;

    public string TargetName { get; set; } = string.Empty;

    public int? TargetYear { get; set; }
}
