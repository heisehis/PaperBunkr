using System.Linq;
using Paperbunkr.App.Services.Scheduling;

namespace Paperbunkr.App.Tests;

public class SchedulerHeavyLaneTests
{
    [Fact]
    public void MetronAccountSync_RunsBesideTheLane()
    {
        var sync = ScheduledTaskCatalog.All.Single(t => t.Id == ScheduledTaskCatalog.MetronSync);

        Assert.False(sync.UsesHeavyJobLane);
    }

    [Fact]
    public void OnlyBackgroundProviderTasks_RunBesideTheLane()
    {
        var exempt = ScheduledTaskCatalog.All.Where(t => !t.UsesHeavyJobLane).Select(t => t.Id).OrderBy(id => id).ToList();

        Assert.Equal(new[] { ScheduledTaskCatalog.EntityImageFill, ScheduledTaskCatalog.FindRelatedSeries, ScheduledTaskCatalog.MetronSync, ScheduledTaskCatalog.VerseDbSync, ScheduledTaskCatalog.WeeklyReleases }.OrderBy(id => id), exempt);
    }
}
