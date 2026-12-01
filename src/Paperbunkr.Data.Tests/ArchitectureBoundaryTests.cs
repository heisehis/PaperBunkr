using System.Linq;

namespace Paperbunkr.Data.Tests;

public class ArchitectureBoundaryTests
{
    [Fact]
    public void Data_DoesNotReferenceApp()
    {
        var referenced = typeof(PaperbunkrDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Paperbunkr.App", referenced);
    }

    [Fact]
    public void Engine_DoesNotReferenceAppOrData()
    {
        var referenced = typeof(cYo.Projects.ComicRack.Engine.BookEventArgs).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Paperbunkr.App", referenced);
        Assert.DoesNotContain("Paperbunkr.Data", referenced);
    }

    [Fact]
    public void Common_ReferencesNothingElseInThisSolution()
    {
        var referenced = typeof(cYo.Common.BitUtility).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();
        Assert.DoesNotContain("Paperbunkr.App", referenced);
        Assert.DoesNotContain("Paperbunkr.Data", referenced);
        Assert.DoesNotContain("Paperbunkr.Engine", referenced);
    }
}
