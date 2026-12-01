using System;
using System.Runtime.CompilerServices;
using Avalonia.Threading;

namespace Paperbunkr.App.Services;

public static class UiThread
{
    public static SwitchAwaitable Switch() => default;

    public readonly struct SwitchAwaitable : INotifyCompletion
    {
        public SwitchAwaitable GetAwaiter() => this;

        public bool IsCompleted => Dispatcher.UIThread.CheckAccess();

        public void OnCompleted(Action continuation) => Dispatcher.UIThread.Post(continuation);

        public void GetResult()
        {
        }
    }
}
