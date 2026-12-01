using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Plugins.Automation;

public interface IMetadataGraph
{
    IReadOnlyList<MediaRelation> GetRelations(Series series);

    IReadOnlyList<Series> GetRelatedSeries(Series series);

    IReadOnlyList<Collection> GetRelatedCollections(Series series);

    IReadOnlyList<MediaRelation> GetRelations(Collection collection);

    IReadOnlyList<Series> GetRelatedSeries(Collection collection);

    IReadOnlyList<Continuity> GetContinuities(Series series);

    IReadOnlyList<Series> GetOtherSeriesInContinuity(Continuity continuity);

    IReadOnlyList<StoryEvent> GetEvents(Issue issue);

    IReadOnlyList<EventMembership> GetMemberships(StoryEvent storyEvent);

    IReadOnlyList<EventRelation> GetEventRelations(StoryEvent storyEvent);

    (ComicAge? Age, decimal Confidence, string? Reason) GetAge(Issue issue);

    IReadOnlyList<Series> GetSeriesFamily(Series series);
}
