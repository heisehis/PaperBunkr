using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Tracking;
using Xunit;

namespace Paperbunkr.Data.Tests;

public class TrackerProgressCalculatorTests
{
    [Fact]
    public void ComputeChapterProgress_NoReadOrInProgressIssues_ReturnsNull()
    {
        var issues = new[] { new Issue { Number = "5" } };

        Assert.Null(TrackerProgressCalculator.ComputeChapterProgress(issues));
    }

    [Fact]
    public void ComputeChapterProgress_ReturnsHighestReadOrInProgressNumber()
    {
        var issues = new[]
        {
            new Issue { Number = "1", LastPageRead = 20, PageCount = 20 },
            new Issue { Number = "3", LastPageRead = 20, PageCount = 20 },
            new Issue { Number = "5" },
        };

        Assert.Equal(3, TrackerProgressCalculator.ComputeChapterProgress(issues));
    }

    [Fact]
    public void ComputeChapterProgress_InProgressIssueCounts_EvenIfNotFullyRead()
    {
        var issues = new[]
        {
            new Issue { Number = "1", LastPageRead = 20, PageCount = 20 },
            new Issue { Number = "2", LastPageRead = 5, PageCount = 20 },
        };

        Assert.Equal(2, TrackerProgressCalculator.ComputeChapterProgress(issues));
    }

    [Fact]
    public void ComputeVolumeProgress_HighestVolumeAmongFullyReadIssues()
    {
        var issues = new[]
        {
            new Issue { Number = "10", Volume = "2", LastPageRead = 20, PageCount = 20 },
            new Issue { Number = "20", Volume = "3", LastPageRead = 20, PageCount = 20 },
            new Issue { Number = "30", Volume = "4", LastPageRead = 5, PageCount = 20 },
        };

        Assert.Equal(3, TrackerProgressCalculator.ComputeVolumeProgress(issues));
    }

    [Fact]
    public void ComputeVolumeProgress_IgnoresYearStyleVolumesAndMissingVolumes()
    {
        var issues = new[]
        {
            new Issue { Number = "1", Volume = "2016", LastPageRead = 20, PageCount = 20 },
            new Issue { Number = "2", LastPageRead = 20, PageCount = 20 },
        };

        Assert.Null(TrackerProgressCalculator.ComputeVolumeProgress(issues));
    }
}
