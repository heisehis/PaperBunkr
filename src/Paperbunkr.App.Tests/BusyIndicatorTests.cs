using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class BusyIndicatorTests
{
    [Fact]
    public void Job_RoundTrips()
    {
        var job = new ActivityJob { Kind = ActivityJobKind.Import, Title = "Importing" };
        var indicator = new BusyIndicator { Job = job };

        Assert.Same(job, indicator.Job);
    }

    [Fact]
    public void NoJob_DoesNotThrow()
    {
        var indicator = new BusyIndicator();

        Assert.Null(indicator.Job);
    }
}
