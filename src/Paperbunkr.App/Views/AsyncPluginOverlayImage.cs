using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.Views;

public sealed class AsyncPluginOverlayImage
{
    private AsyncPluginOverlayImage()
    {
    }

    public static PluginHostService? PluginHost { get; set; }

    public static bool HasOverlayCommands =>
        PluginHost is { } host && host.Engine.GetCommands(PluginHooks.DrawThumbnailOverlay).Any();

    public static readonly AttachedProperty<int?> SourceIdProperty =
        AvaloniaProperty.RegisterAttached<AsyncPluginOverlayImage, Image, int?>("SourceId");

    private static readonly AttachedProperty<long> GenerationProperty =
        AvaloniaProperty.RegisterAttached<AsyncPluginOverlayImage, Image, long>("Generation");

    private static readonly ConcurrentDictionary<int, Bitmap?> s_cache = new();

    private static readonly ConcurrentDictionary<int, Task<Bitmap?>> s_inflight = new();

    static AsyncPluginOverlayImage()
    {
        SourceIdProperty.Changed.AddClassHandler<Image>(OnSourceIdChanged);
    }

    public static void SetSourceId(Image target, int? value) => target.SetValue(SourceIdProperty, value);

    public static int? GetSourceId(Image target) => target.GetValue(SourceIdProperty);

    private static void OnSourceIdChanged(Image image, AvaloniaPropertyChangedEventArgs e)
    {
        long generation = image.GetValue(GenerationProperty) + 1;
        image.SetValue(GenerationProperty, generation);

        if (e.NewValue is not int issueId || PluginHost is null)
        {
            image.Source = null;
            return;
        }

        if (s_cache.TryGetValue(issueId, out var cached))
        {
            image.Source = cached;
            return;
        }

        image.Source = null;

        var decode = s_inflight.GetOrAdd(issueId, id => Task.Run(() => DecodeOverlayAsync(id)));
        decode.ContinueWith(
            t =>
            {
                s_inflight.TryRemove(issueId, out _);
                var result = t.IsCompletedSuccessfully ? t.Result : null;
                Dispatcher.UIThread.Post(() => Apply(image, issueId, generation, result));
            },
            TaskScheduler.Default);
    }

    private static async Task<Bitmap?> DecodeOverlayAsync(int issueId)
    {
        if (PluginHost is null)
        {
            return null;
        }

        var commands = PluginHost.Engine.GetCommands(PluginHooks.DrawThumbnailOverlay).ToList();
        if (commands.Count == 0)
        {
            return null;
        }

        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Find(issueId);
        if (issue is null)
        {
            return null;
        }

        foreach (var command in commands)
        {
            if (command.Environment is null)
            {
                continue;
            }

            var result = await PluginHost.RunCommandAsync(command, new DrawThumbnailOverlayHookGlobals { Environment = command.Environment, Book = issue }).ConfigureAwait(false);
            if (!result.Success || result.ReturnValue is not byte[] bytes)
            {
                continue;
            }

            try
            {
                return new Bitmap(new MemoryStream(bytes));
            }
            catch
            {
            }
        }

        return null;
    }

    internal static void Apply(Image image, int issueId, long generation, Bitmap? decoded)
    {
        if (image.GetValue(GenerationProperty) != generation)
        {
            return;
        }

        s_cache[issueId] = decoded;
        image.Source = decoded;
    }
}
