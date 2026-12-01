using System;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Platform;
using FluentAvalonia.Styling;

namespace Paperbunkr.App.Services;

internal static class FluentAvaloniaWorkarounds
{
    public static void SuppressColorValuesChangedHandler()
    {
        try
        {
            var theme = Application.Current?.Styles.OfType<FluentAvaloniaTheme>().FirstOrDefault();
            var settings = Application.Current?.PlatformSettings;
            if (settings is null)
            {
                DiagnosticsService.LogMilestone("FA color-handler suppression: PlatformSettings unavailable - skipped");
                return;
            }

            var field = FindColorValuesChangedField(settings);
            var before = (field?.GetValue(settings) as Delegate)?.GetInvocationList().Length ?? -1;

            bool removedPrecise = false;
            if (theme is not null)
            {
                var method = typeof(FluentAvaloniaTheme).GetMethod(
                    "OnPlatformColorValuesChanged",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (method is not null)
                {
                    var handler = (EventHandler<PlatformColorValues>)Delegate.CreateDelegate(
                        typeof(EventHandler<PlatformColorValues>), theme, method);
                    settings.ColorValuesChanged -= handler;
                    removedPrecise = true;
                }
            }

            var afterPrecise = (field?.GetValue(settings) as Delegate)?.GetInvocationList().Length ?? -1;

            bool wiped = false;
            if (field is not null && afterPrecise > 0)
            {
                var current = field.GetValue(settings) as Delegate;
                var list = current?.GetInvocationList() ?? Array.Empty<Delegate>();
                if (list.Length > 0 && list.All(d =>
                        d.Target is FluentAvaloniaTheme ||
                        (d.Target?.GetType().Namespace?.StartsWith("FluentAvalonia", StringComparison.Ordinal) ?? false)))
                {
                    field.SetValue(settings, null);
                    wiped = true;
                }
            }

            var afterFinal = (field?.GetValue(settings) as Delegate)?.GetInvocationList().Length ?? -1;
            DiagnosticsService.LogMilestone(
                $"FA color-handler suppression: theme={(theme is null ? "missing" : "found")} " +
                $"field={(field is null ? "not-found" : field.Name)} count {before}->{afterPrecise}->{afterFinal} " +
                $"precise={removedPrecise} wiped={wiped}");
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"FA color-handler suppression failed: {ex.GetType().Name} {ex.Message}");
        }
    }

    private static FieldInfo? FindColorValuesChangedField(IPlatformSettings settings)
    {
        for (var type = settings.GetType(); type is not null; type = type.BaseType)
        {
            var field = type
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .FirstOrDefault(f =>
                    typeof(Delegate).IsAssignableFrom(f.FieldType) &&
                    f.Name.Contains("ColorValuesChanged", StringComparison.Ordinal));
            if (field is not null)
            {
                return field;
            }
        }

        return null;
    }
}
