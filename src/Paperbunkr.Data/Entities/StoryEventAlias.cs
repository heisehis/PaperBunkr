namespace Paperbunkr.Data.Entities;

public class StoryEventAlias
{
    public int Id { get; set; }

    public int StoryEventId { get; set; }

    public StoryEvent? StoryEvent { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public StoryEventAliasSource Source { get; set; }
}

public enum StoryEventAliasSource
{
    Merge = 0,

    Provider = 1,
}
