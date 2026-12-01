using System.Collections.Generic;
using System.Linq;
using Avalonia.Logging;

namespace Paperbunkr.App.Services;

public sealed class CompositeLogSink : ILogSink
{
    private readonly ILogSink[] _sinks;

    public CompositeLogSink(params ILogSink?[] sinks) =>
        _sinks = sinks.Where(s => s is not null).Cast<ILogSink>().ToArray();

    public static void EnsureRenderCaptureInstalled()
    {
        if (Logger.Sink is not CompositeLogSink)
        {
            Logger.Sink = new CompositeLogSink(Logger.Sink, new DiagnosticsLogSink());
        }
    }

    public bool IsEnabled(LogEventLevel level, string area)
    {
        foreach (var sink in _sinks)
        {
            if (SafeIsEnabled(sink, level, area))
            {
                return true;
            }
        }

        return false;
    }

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
    {
        foreach (var sink in _sinks)
        {
            try
            {
                sink.Log(level, area, source, messageTemplate);
            }
            catch
            {
            }
        }
    }

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        foreach (var sink in _sinks)
        {
            try
            {
                sink.Log(level, area, source, messageTemplate, propertyValues);
            }
            catch
            {
            }
        }
    }

    private static bool SafeIsEnabled(ILogSink sink, LogEventLevel level, string area)
    {
        try
        {
            return sink.IsEnabled(level, area);
        }
        catch
        {
            return false;
        }
    }

    internal IReadOnlyList<ILogSink> Sinks => _sinks;
}
