using System;
using Avalonia.Threading;

namespace Paperbunkr.App.Tests;

public static class TestDispatcher
{
    public static void Drain()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            throw new InvalidOperationException(
                $"TestDispatcher.Drain() called on thread {Environment.CurrentManagedThreadId}, which does not own " +
                "Dispatcher.UIThread. Tests must run on the bootstrap thread (see PinnedThreadTestFramework).");
        }

        Dispatcher.UIThread.RunJobs();
    }
}
