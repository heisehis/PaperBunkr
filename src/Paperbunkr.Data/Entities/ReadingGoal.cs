namespace Paperbunkr.Data.Entities;

public class ReadingGoal
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public GoalMetric Metric { get; set; }

    public long Target { get; set; }

    public GoalPeriodKind PeriodKind { get; set; }

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    public GoalScopeKind ScopeKind { get; set; }

    public string? ScopeValue { get; set; }

    public DateTime CreatedUtc { get; set; }

    public GoalKind Kind { get; set; }

    public bool DistinctOnly { get; set; }

    public List<ReadingGoalScope> Scopes { get; set; } = new();
}

public class ReadingGoalScope
{
    public int Id { get; set; }

    public int ReadingGoalId { get; set; }

    public ReadingGoal? ReadingGoal { get; set; }

    public GoalScopeKind Kind { get; set; }

    public string? Value { get; set; }

    public string? Label { get; set; }
}

public enum GoalMetric
{
    Items,
    Pages,
}

public enum GoalKind
{
    Count,
    Finish,
}

public enum GoalPeriodKind
{
    ThisYear,
    ThisMonth,
    Custom,

    NoDeadline,
}

public enum GoalScopeKind
{
    Library,
    Series,
    Publisher,
    Genre,
    ReadingList,
    Collection,
    StoryEvent,
    Continuity,
    Creator,
    MediaType,
}
