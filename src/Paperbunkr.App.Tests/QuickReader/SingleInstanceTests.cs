using System.Collections.Concurrent;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Tests.QuickReader;

public sealed class SingleInstanceTests
{
    private static string Name() => "Paperbunkr_Test_" + Guid.NewGuid().ToString("N");

    [Fact]
    public void ASecondLaunch_HandsItsArgumentsToTheFirst()
    {
        string name = Name();
        using var first = SingleInstance.Create(name);
        var received = new BlockingCollection<string[]>();
        first.SetHandler(received.Add);
        using var second = SingleInstance.Create(name);

        Assert.True(first.IsPrimary);
        Assert.False(second.IsPrimary);
        Assert.True(second.TryForward(["--open", "issue:5"], TimeSpan.FromSeconds(5)));
        Assert.True(received.TryTake(out var args, TimeSpan.FromSeconds(5)));
        Assert.Equal(new[] { "--open", "issue:5" }, args);
    }

    [Fact]
    public void ArgumentsSentBeforeAHandlerExists_AreKept()
    {
        string name = Name();
        using var first = SingleInstance.Create(name);
        using var second = SingleInstance.Create(name);
        Assert.True(second.TryForward(["a"], TimeSpan.FromSeconds(5)));
        Assert.True(second.TryForward(["b"], TimeSpan.FromSeconds(5)));

        var received = new List<string>();
        first.SetHandler(args => received.Add(args[0]));

        Assert.Equal(new[] { "a", "b" }, received);
    }

    [Fact]
    public void WithNobodyListening_ForwardingGivesUp()
    {
        string name = Name();
        using var held = new Mutex(initiallyOwned: false, name);
        using var second = SingleInstance.Create(name);

        Assert.False(second.IsPrimary);
        Assert.False(second.TryForward(["a"], TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public void ADifferentName_IsItsOwnFirstInstance()
    {
        using var one = SingleInstance.Create(Name());
        using var other = SingleInstance.Create(Name());

        Assert.True(one.IsPrimary);
        Assert.True(other.IsPrimary);
    }

    [Fact]
    public void Route_AQuickReaderReadsComicsAndBecomesTheFullAppForAnythingElse()
    {
        string comic = Path.Combine(Path.GetTempPath(), $"paperbunkr_route_{Guid.NewGuid():N}.cbz");
        File.WriteAllText(comic, "x");
        try
        {
            Assert.Equal(InstanceRoute.ReadInQuickReader, InstanceRouting.Route(true, [comic], out _));
            Assert.Equal(InstanceRoute.BecomeFullApp, InstanceRouting.Route(true, [], out _));
            Assert.Equal(InstanceRoute.BecomeFullApp, InstanceRouting.Route(true, ["--open", "series:1"], out _));
            Assert.Equal(InstanceRoute.HandleInFullApp, InstanceRouting.Route(false, [comic], out _));
        }
        finally
        {
            File.Delete(comic);
        }
    }
}
