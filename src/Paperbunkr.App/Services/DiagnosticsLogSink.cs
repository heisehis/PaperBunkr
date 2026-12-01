using System.Text.RegularExpressions;
using Avalonia.Logging;

namespace Paperbunkr.App.Services;

public sealed class DiagnosticsLogSink : ILogSink
{
    private static readonly string[] Areas = { LogArea.Platform, LogArea.Win32Platform, LogArea.Visual };

    private static readonly Regex TemplateHole = new(@"\{@?\w+\}", RegexOptions.Compiled);

    public bool IsEnabled(LogEventLevel level, string area) =>
        level >= LogEventLevel.Warning && System.Array.IndexOf(Areas, area) >= 0;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        Emit(level, area, messageTemplate, null);

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
        Emit(level, area, messageTemplate, propertyValues);

    private static void Emit(LogEventLevel level, string area, string messageTemplate, object?[]? propertyValues)
    {
        if (!(level >= LogEventLevel.Warning && System.Array.IndexOf(Areas, area) >= 0))
        {
            return;
        }

        try
        {
            string message = Format(messageTemplate, propertyValues);
            DiagnosticsService.LogMilestone($"[render] {area}/{level}: {message}");
        }
        catch
        {
        }
    }

    private static string Format(string template, object?[]? values)
    {
        if (values is null || values.Length == 0)
        {
            return template;
        }

        int index = 0;
        return TemplateHole.Replace(template, match =>
            index < values.Length ? values[index++]?.ToString() ?? "null" : match.Value);
    }
}
