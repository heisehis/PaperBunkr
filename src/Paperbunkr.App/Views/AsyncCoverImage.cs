using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Views;

public sealed class AsyncCoverImage
{
    private AsyncCoverImage()
    {
    }

    public static readonly AttachedProperty<string?> SourceIdProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, string?>("SourceId");

    private static readonly AttachedProperty<long> GenerationProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, long>("Generation");

    private static readonly ConcurrentDictionary<string, Task<Bitmap?>> s_inflight = new();

    public static readonly AttachedProperty<double> DecodeWidthProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, double>("DecodeWidth");

    public static readonly AttachedProperty<bool> GridModeProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, bool>("GridMode");

    private static readonly AttachedProperty<CoverDecodeQueue.Ticket?> TicketProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, CoverDecodeQueue.Ticket?>("Ticket");

    private static readonly AttachedProperty<Bitmap?> LeaseProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, Bitmap?>("Lease");

    private static readonly AttachedProperty<bool> LeaseHookedProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, bool>("LeaseHooked");

    private static readonly AttachedProperty<bool> ReleasedOnDetachProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, bool>("ReleasedOnDetach");

    private static readonly AttachedProperty<long> RetryGenerationProperty =
        AvaloniaProperty.RegisterAttached<AsyncCoverImage, Image, long>("RetryGeneration");

    private static double s_lastRenderScaling = 1.0;

    public static void NoteRenderScaling(double? scaling)
    {
        if (scaling is > 0)
        {
            s_lastRenderScaling = scaling.Value;
        }
    }

    static AsyncCoverImage()
    {
        SourceIdProperty.Changed.AddClassHandler<Image>((image, e) => Refresh(image, e.NewValue as string));
        DecodeWidthProperty.Changed.AddClassHandler<Image>((image, _) =>
        {
            if (GetSourceId(image) is { } stem)
            {
                Refresh(image, stem);
            }
        });
        Paperbunkr.App.Controls.RouteHost.IsScreenShowingProperty.Changed.AddClassHandler<Image>((image, e) =>
        {
            if (!image.GetValue(LeaseHookedProperty))
            {
                return;
            }

            if (e.NewValue is false)
            {
                ReleaseLease(image);
            }
            else if (Avalonia.VisualTree.VisualExtensions.IsAttachedToVisualTree(image))
            {
                RestoreLease(image);
            }
        });
    }

    private static void ReleaseLease(Image image)
    {
        if (image.GetValue(LeaseProperty) is { } lease)
        {
            image.Source = null;
            image.SetValue(LeaseProperty, null);
            image.SetValue(ReleasedOnDetachProperty, true);
            GridCoverCache.Shared.Release(lease);
        }
    }

    private static void RestoreLease(Image image)
    {
        if (image.GetValue(ReleasedOnDetachProperty) && GetSourceId(image) is { } stem)
        {
            Refresh(image, stem);
        }
    }

    public static void SetGridMode(Image target, bool value) => target.SetValue(GridModeProperty, value);

    public static bool GetGridMode(Image target) => target.GetValue(GridModeProperty);

    public static void SetDecodeWidth(Image target, double value) => target.SetValue(DecodeWidthProperty, value);

    public static double GetDecodeWidth(Image target) => target.GetValue(DecodeWidthProperty);

    public static void SetSourceId(Image target, string? value) => target.SetValue(SourceIdProperty, value);

    public static string? GetSourceId(Image target) => target.GetValue(SourceIdProperty);

    private static void SetPlaceholder(Image image, bool missing)
    {
        if (image.Parent is not Panel panel)
        {
            return;
        }

        foreach (var child in panel.Children)
        {
            if (child is PlaceholderCoverText placeholder)
            {
                placeholder.SetMissing(missing);
                return;
            }
        }
    }

    private static void Refresh(Image image, string? newStem)
    {
        var previousLease = image.GetValue(LeaseProperty);
        image.SetValue(LeaseProperty, null);
        image.SetValue(ReleasedOnDetachProperty, false);
        try
        {
            RefreshCore(image, newStem);
        }
        finally
        {
            if (previousLease is not null)
            {
                GridCoverCache.Shared.Release(previousLease);
            }
        }
    }

    private static void EnsureLeaseHooks(Image image)
    {
        if (image.GetValue(LeaseHookedProperty))
        {
            return;
        }

        image.SetValue(LeaseHookedProperty, true);
        image.DetachedFromVisualTree += static (sender, _) =>
        {
            if (sender is Image detached)
            {
                ReleaseLease(detached);
            }
        };
        image.AttachedToVisualTree += static (sender, _) =>
        {
            if (sender is Image attached && Paperbunkr.App.Controls.RouteHost.GetIsScreenShowing(attached))
            {
                RestoreLease(attached);
            }
        };
    }

    private static void RefreshCore(Image image, string? newStem)
    {
        long generation = image.GetValue(GenerationProperty) + 1;
        image.SetValue(GenerationProperty, generation);
        SetPlaceholder(image, missing: false);

        if (image.GetValue(TicketProperty) is { } oldTicket)
        {
            oldTicket.Cancel();
            image.SetValue(TicketProperty, null);
        }

        if (newStem is not string stem)
        {
            image.Source = null;
            return;
        }

        double decodeWidth = GetDecodeWidth(image);
        if (!CoverPipelineStats.ForceLegacyCoverPath && (GetGridMode(image) || decodeWidth > 0))
        {
            if (decodeWidth > 0)
            {
                RefreshFromGridCache(image, stem, generation, decodeWidth);
            }
            else
            {
                image.Source = null;
            }

            return;
        }

        if (CoverImageCache.TryGetCached(stem, out var cached))
        {
            CoverPipelineStats.CacheHit();
            Paint(image, stem, cached);
            if (cached is not null && CoverFingerprint.TryGetId(stem, out int cachedId))
            {
                CoverAspectRatioStore.Report(cachedId, cached.PixelSize.Width, cached.PixelSize.Height);
            }

            return;
        }

        image.Source = null;
        CoverPipelineStats.CacheMiss();

        var decode = s_inflight.GetOrAdd(stem, static key => Task.Run(() =>
        {
            CoverPipelineStats.DecodeStarted();
            return CoverImageCache.DecodeFromDisk(key);
        }));
        decode.ContinueWith(
            t =>
            {
                s_inflight.TryRemove(stem, out _);
                var result = t.IsCompletedSuccessfully ? t.Result : null;
                Dispatcher.UIThread.Post(() => Apply(image, stem, generation, result));
            },
            TaskScheduler.Default);
    }

    private static void RefreshFromGridCache(Image image, string stem, long generation, double decodeWidth)
    {
        double scaling = TopLevel.GetTopLevel(image)?.RenderScaling ?? s_lastRenderScaling;
        int bucket = GridCoverCache.BucketFor(decodeWidth, scaling);

        EnsureLeaseHooks(image);

        if (GridCoverCache.Shared.TryLease(stem, bucket, out var cached))
        {
            CoverPipelineStats.CacheHit();
            image.SetValue(LeaseProperty, cached);
            Paint(image, stem, cached);
            if (cached is not null && CoverFingerprint.TryGetId(stem, out int cachedId))
            {
                CoverAspectRatioStore.Report(cachedId, cached.PixelSize.Width, cached.PixelSize.Height);
            }

            return;
        }

        image.Source = null;
        CoverPipelineStats.CacheMiss();

        CoverPipelineStats.GridRequested();
        var ticket = CoverDecodeQueue.Shared.Request(
            stem,
            bucket,
            CoverDecodeQueue.Priority.Visible,
            decoded => Dispatcher.UIThread.Post(() => ApplyGrid(image, stem, bucket, generation, decoded)));
        image.SetValue(TicketProperty, ticket);
    }

    internal static void ApplyGrid(Image image, string stem, int bucket, long generation, Bitmap? decoded)
    {
        if (image.GetValue(GenerationProperty) != generation)
        {
            CoverPipelineStats.DecodeWasted();
            CoverPipelineStats.WastedBecauseStale();
            return;
        }

        if (decoded is null)
        {
            CoverPipelineStats.DecodeWasted();
            CoverPipelineStats.WastedBecauseEmpty();
            SetPlaceholder(image, missing: true);
            return;
        }

        image.SetValue(TicketProperty, null);
        if (!GridCoverCache.Shared.TryLease(stem, bucket, out var leased) || leased is null)
        {
            CoverPipelineStats.DecodeWasted();
            if (image.GetValue(RetryGenerationProperty) != generation)
            {
                image.SetValue(RetryGenerationProperty, generation + 1);
                Refresh(image, stem);
            }

            return;
        }

        CoverPipelineStats.DecodeApplied();
        image.SetValue(LeaseProperty, leased);
        PaintNewlyDecoded(image, stem, leased);
    }

    private static Transitions BuildFadeTransitions() => new()
    {
        new DoubleTransition
        {
            Property = Visual.OpacityProperty,
            Duration = Paperbunkr.App.Theming.Motion.MotionPolicy.Resolve(Paperbunkr.App.Theming.Motion.MotionRole.Replace).Fade,
            Easing = Application.Current is { } app && app.TryGetResource("PbMotionEase", null, out var ease) && ease is Easing curve ? curve : new LinearEasing(),
        },
    };

    private static readonly System.Collections.Generic.HashSet<string> s_fadedStems = new(StringComparer.Ordinal);

    private static bool s_fadeWasOn;

    private static void Paint(Image image, string stem, Bitmap? source)
    {
        source = CoverArtFilterer.Filter(source);
        image.Transitions = null;

        bool fadeOn = CosmeticThumbnailSettings.FadeInThumbnails
            && (Application.Current is null || Paperbunkr.App.Theming.Motion.MotionPolicy.AllowsMotion(Paperbunkr.App.Theming.Motion.MotionRole.Replace));
        if (fadeOn && !s_fadeWasOn)
        {
            s_fadedStems.Clear();
        }

        s_fadeWasOn = fadeOn;

        if (fadeOn && source is not null && s_fadedStems.Add(stem))
        {
            image.Opacity = 0;
            image.Source = source;
            image.Transitions = BuildFadeTransitions();
            image.Opacity = 1;
            return;
        }

        image.Opacity = 1;
        image.Source = source;
    }

    internal static void Apply(Image image, string stem, long generation, Bitmap? decoded)
    {
        if (image.GetValue(GenerationProperty) != generation)
        {
            CoverPipelineStats.DecodeWasted();
            return;
        }

        if (decoded is null)
        {
            CoverPipelineStats.DecodeWasted();
            SetPlaceholder(image, missing: true);
            return;
        }

        CoverPipelineStats.DecodeApplied();

        var source = CoverImageCache.StoreIfAbsent(stem, decoded);
        PaintNewlyDecoded(image, stem, source);
    }

    private static void PaintNewlyDecoded(Image image, string stem, Bitmap source)
    {
        Paint(image, stem, source);

        if (CoverFingerprint.TryGetId(stem, out int decodedId))
        {
            CoverAspectRatioStore.Report(decodedId, source.PixelSize.Width, source.PixelSize.Height);
        }
    }
}
