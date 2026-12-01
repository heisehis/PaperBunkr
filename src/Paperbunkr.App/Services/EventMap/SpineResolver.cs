using System.Linq;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services.EventMap;

public static class SpineResolver
{
    public const int ForceRelay = EventSpineResolver.ForceRelay;

    public static SpineChoice Resolve(EventMapSource source)
    {
        int? autoMatch = EventSpineResolver.FindNameMatch(source.EventName, source.Rows.Select(r => (r.SeriesId, r.SeriesName)).ToList());

        if (source.SpineSeriesId == ForceRelay)
        {
            return new SpineChoice(null, SpineSource.None, autoMatch);
        }

        if (source.SpineSeriesId is int saved && source.Rows.Any(r => r.SeriesId == saved))
        {
            return new SpineChoice(saved, SpineSource.User, autoMatch);
        }

        int? relation = EventSpineResolver.FindRelationMatch(source.Rows.Select(r => (r.SeriesId, r.SeriesName)).ToList(), source.UserRelations);
        if (relation is int related) return new SpineChoice(related, SpineSource.Relation, autoMatch);
        return autoMatch is int auto
            ? new SpineChoice(auto, SpineSource.Auto, autoMatch)
            : new SpineChoice(null, SpineSource.None, null);
    }
}
