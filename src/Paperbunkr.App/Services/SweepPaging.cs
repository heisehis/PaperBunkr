using System;
using System.Threading;

namespace Paperbunkr.App.Services;

internal static class SweepPaging
{
    public const int DefaultPageSize = 250;

    public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(10);

    public static void PauseBetweenPages(CancellationToken ct)
    {
        ct.WaitHandle.WaitOne(Pause);
        ct.ThrowIfCancellationRequested();
    }
}
