using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public static class EntranceAnimation
{
    private const int PerItemDelayMs = 20;
    private const int MaxStaggerIndex = 5;

    public static readonly AttachedProperty<bool> OneShotProperty =
        AvaloniaProperty.RegisterAttached<ItemsControl, bool>("OneShot", typeof(EntranceAnimation), defaultValue: true);

    public static bool GetOneShot(ItemsControl itemsControl) => itemsControl.GetValue(OneShotProperty);
    public static void SetOneShot(ItemsControl itemsControl, bool value) => itemsControl.SetValue(OneShotProperty, value);

    private static readonly ConditionalWeakTable<ItemsControl, EntranceWindow> Windows = new();

    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<ItemsControl, bool>("Enabled", typeof(EntranceAnimation));

    public static bool GetEnabled(ItemsControl itemsControl) => itemsControl.GetValue(EnabledProperty);
    public static void SetEnabled(ItemsControl itemsControl, bool value) => itemsControl.SetValue(EnabledProperty, value);

    private static readonly ConditionalWeakTable<ItemsControl, object?> Wired = new();

    private static readonly ConditionalWeakTable<StyledElement, DispatcherTimer> PendingTimers = new();

    static EntranceAnimation()
    {
        EnabledProperty.Changed.AddClassHandler<ItemsControl>((itemsControl, e) =>
        {
            EnsureWired(itemsControl);
            if (e.GetNewValue<bool>())
            {
                Windows.GetOrCreateValue(itemsControl).Arm();
            }
        });
    }

    private static void EnsureWired(ItemsControl itemsControl)
    {
        if (Wired.TryGetValue(itemsControl, out _))
        {
            return;
        }

        Wired.Add(itemsControl, null);

        itemsControl.ContainerPrepared += (_, e) =>
        {
            if (e.Container is StyledElement container)
            {
                bool enabled = GetEnabled(itemsControl) && MotionPolicy.Resolve(MotionRole.Replace).Enabled;
                if (enabled && GetOneShot(itemsControl))
                {
                    enabled = Windows.GetOrCreateValue(itemsControl).IsOpen(Stopwatch.GetTimestamp());
                }

                Prepare(itemsControl, container, e.Index, enabled);
            }
        };
    }

    private sealed class TailBatch
    {
        public readonly List<StyledElement> Containers = new();
        public DispatcherTimer? Timer;
    }

    private static readonly ConditionalWeakTable<ItemsControl, TailBatch> Tails = new();

    private static void Prepare(ItemsControl owner, StyledElement container, int index, bool enabled)
    {
        if (PendingTimers.TryGetValue(container, out var existingTimer))
        {
            existingTimer.Stop();
            PendingTimers.Remove(container);
        }

        container.Classes.Remove("entered");

        if (!enabled)
        {
            container.Classes.Remove("entranceReady");
            return;
        }

        container.Classes.Add("entranceReady");

        int delayMs = ComputeDelayMs(index, !MotionPolicy.AllowsMotion(MotionRole.Replace));
        if (delayMs == 0)
        {
            Dispatcher.UIThread.Post(() => container.Classes.Add("entered"));
            return;
        }

        if (index >= MaxStaggerIndex)
        {
            var tail = Tails.GetOrCreateValue(owner);
            tail.Containers.Add(container);
            if (tail.Timer is null)
            {
                Paperbunkr.App.Services.CoverPipelineStats.EntranceTimerArmed();
                var tailTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs) };
                tailTimer.Tick += (_, _) =>
                {
                    tailTimer.Stop();
                    tail.Timer = null;
                    foreach (var waiting in tail.Containers)
                    {
                        waiting.Classes.Add("entered");
                    }

                    tail.Containers.Clear();
                };
                tail.Timer = tailTimer;
                tailTimer.Start();
            }

            return;
        }

        Paperbunkr.App.Services.CoverPipelineStats.EntranceTimerArmed();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            PendingTimers.Remove(container);
            container.Classes.Add("entered");
        };
        PendingTimers.Add(container, timer);
        timer.Start();
    }

    internal static int ComputeDelayMs(int index, bool reducedMotion) =>
        reducedMotion ? 0 : Math.Min(index, MaxStaggerIndex) * PerItemDelayMs;

    internal sealed class EntranceWindow
    {
        public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(500);

        private bool _armed;
        private bool _opened;
        private long _openedAt;

        public void Arm()
        {
            _armed = true;
            _opened = false;
        }

        public bool IsOpen(long nowTimestamp)
        {
            if (!_armed)
            {
                return false;
            }

            if (!_opened)
            {
                _opened = true;
                _openedAt = nowTimestamp;
                return true;
            }

            return Stopwatch.GetElapsedTime(_openedAt, nowTimestamp) < Duration;
        }
    }
}
