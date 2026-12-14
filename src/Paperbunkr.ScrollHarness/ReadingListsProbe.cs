using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;

namespace Paperbunkr.ScrollHarness;

internal static class ReadingListsProbe
{
    public static int Run(string[] args)
    {
        if (AppDataPaths.RootOverride is null)
        {
            Console.Error.WriteLine("Set PAPERBUNKR_DATA_DIR to a COPY of the data folder.");
            return 2;
        }

        string? dump = ReadArgValue(args, "--dump");
        int repeats = int.TryParse(ReadArgValue(args, "--repeat"), out int r) ? r : 3;

        IconProvider.Current.Register<FontAwesomeIconProvider>().Register<MaterialDesignIconProvider>();
        AppBuilder.Configure<Paperbunkr.App.App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = true })
            .SetupWithoutStarting();
        EfUiThreadMonitor.Install();

        var picker = DispatchProxy.Create<IFilePickerService, NullProxy>();
        var gallery = new ReadingGalleryViewModel(picker, new ActivityService(), null, _ => { }, _ => Task.CompletedTask);

        Console.WriteLine($"=== Reading Lists gallery Refresh (Debug={IsDebug()}) ===");
        for (int i = 0; i < repeats; i++)
        {
            EfUiThreadMonitor.Scope = $"Refresh #{i + 1}";
            EfUiThreadMonitor.TakeUiHits();
            long t0 = Stopwatch.GetTimestamp();
            gallery.Refresh();
            double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            var hits = EfUiThreadMonitor.TakeUiHits();
            Console.WriteLine($"Refresh #{i + 1}: {ms,8:F0} ms on the calling thread; EF {hits.Count} cmds {hits.Sum(h => h.Ms):F0} ms; tiles {gallery.Tiles.Count}, continue {gallery.ContinueCards.Count}, tags {gallery.TagChips.Count}");
            if (i == 0)
            {
                EfUiThreadMonitor.PrintSummary("first Refresh", hits);
            }

            for (int pump = 0; pump < 20; pump++)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(10);
            }
        }

        if (dump is not null)
        {
            var sb = new StringBuilder();
            Describe(sb, "tile", gallery.Tiles);
            Describe(sb, "continue", gallery.ContinueCards);
            Describe(sb, "tag", gallery.TagChips);
            File.WriteAllText(dump, sb.ToString());
            Console.WriteLine($"dumped {gallery.Tiles.Count + gallery.ContinueCards.Count + gallery.TagChips.Count} rows to {dump}");
        }

        return 0;
    }

    private static void Describe(StringBuilder sb, string kind, IEnumerable items)
    {
        foreach (object? item in items)
        {
            if (item is null)
            {
                continue;
            }

            sb.Append(kind);
            foreach (var property in item.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                if (property.GetIndexParameters().Length > 0)
                {
                    continue;
                }

                object? value;
                try
                {
                    value = property.GetValue(item);
                }
                catch (TargetInvocationException)
                {
                    continue;
                }

                string? text = Format(value);
                if (text is not null)
                {
                    sb.Append('\t').Append(property.Name).Append('=').Append(text);
                }
            }

            sb.Append('\n');
        }
    }

    private static string? Format(object? value)
    {
        switch (value)
        {
            case null:
                return "null";
            case string s:
                return s;
            case bool or int or long or double or float or decimal or DateTime or Enum:
                return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            case IEnumerable sequence:
                var parts = new List<string>();
                foreach (object? element in sequence)
                {
                    string? part = element switch
                    {
                        null => "null",
                        string or bool or int or long or double or Enum => Convert.ToString(element, System.Globalization.CultureInfo.InvariantCulture),
                        _ when element.GetType().IsValueType || element.GetType().Name.EndsWith("Segment", StringComparison.Ordinal) => element.ToString(),
                        _ => null,
                    };
                    if (part is null)
                    {
                        return null;
                    }

                    parts.Add(part);
                }

                return "[" + string.Join("|", parts) + "]";
            default:
                return value.GetType().IsValueType || value.GetType().IsSealed && value.GetType().Name.EndsWith("Segment", StringComparison.Ordinal) ? value.ToString() : null;
        }
    }

    private static string? ReadArgValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static bool IsDebug()
    {
#if DEBUG
        return true;
#else
        return false;
#endif
    }

    public class NullProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var type = targetMethod?.ReturnType;
            if (type is null || type == typeof(void))
            {
                return null;
            }

            if (type == typeof(Task))
            {
                return Task.CompletedTask;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var inner = type.GetGenericArguments()[0];
                object? fallback = inner.IsValueType ? Activator.CreateInstance(inner) : null;
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner).Invoke(null, new[] { fallback });
            }

            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }
}
