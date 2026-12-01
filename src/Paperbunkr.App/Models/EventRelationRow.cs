using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public sealed class EventRelationRow(int storyEventId, string title, string contextLabel)
{
    public int StoryEventId { get; } = storyEventId;

    public string Title { get; } = title;

    public string ContextLabel { get; } = contextLabel;

    public ObservableCollection<PosterRailItem> Items { get; } = new();
}
