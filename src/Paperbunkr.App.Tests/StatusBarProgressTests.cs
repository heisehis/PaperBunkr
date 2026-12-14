using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class StatusBarProgressTests
{
    private static (ActivityService Service, StatusBarViewModel View) Create()
    {
        var service = new ActivityService(dispatch: a => a(), recordRun: _ => { });
        var view = new StatusBarViewModel(service, () => (0, 0), () => { });
        return (service, view);
    }

    [Fact]
    public void NoJobs_ShowsNoProgress()
    {
        var (_, view) = Create();

        Assert.False(view.HasActiveJobs);
        Assert.Equal(0, view.OverallProgress);
        Assert.False(view.HasSingleJob);
        Assert.Equal(string.Empty, view.SingleJobPercentText);
    }

    [Fact]
    public void OneDeterminateJob_ReportsItsFractionAndPercent()
    {
        var (service, view) = Create();

        var job = service.StartJob(ActivityJobKind.LibraryScan, "Scan");
        job.Report(42, 100, "42 / 100");

        Assert.True(view.HasActiveJobs);
        Assert.True(view.HasSingleJob);
        Assert.False(view.IsProgressIndeterminate);
        Assert.Equal(0.42, view.OverallProgress, 3);
        Assert.Equal("42%", view.SingleJobPercentText);
    }

    [Fact]
    public void SeveralJobs_AverageByItemCount_AndHaveNoSinglePercent()
    {
        var (service, view) = Create();

        service.StartJob(ActivityJobKind.LibraryScan, "A").Report(10, 20, null);
        service.StartJob(ActivityJobKind.LibraryScan, "B").Report(0, 20, null);

        Assert.False(view.HasSingleJob);
        Assert.Equal(0.25, view.OverallProgress, 3);
        Assert.Equal(string.Empty, view.SingleJobPercentText);
    }

    [Fact]
    public void AnIndeterminateJob_MakesTheLineIndeterminate()
    {
        var (service, view) = Create();

        service.StartJob(ActivityJobKind.LibraryScan, "A");

        Assert.True(view.HasActiveJobs);
        Assert.True(view.IsProgressIndeterminate);
        Assert.Equal(0, view.OverallProgress);
    }
}
