using System;
using System.IO;
using System.Linq;
using Paperbunkr.App.Models;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class HomeLayoutUpgrade
{
    public const string MarkerName = "home-longbox.applied";

    public static void Run(PaperbunkrDbContext context, string? folder = null)
    {
        folder ??= Path.GetDirectoryName(PaperbunkrDbContext.DatabasePathOverride ?? PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".";
        string marker = Path.Combine(folder, MarkerName);
        if (File.Exists(marker))
        {
            return;
        }

        var settings = context.GetOrCreateAppSettings();
        if (!string.IsNullOrWhiteSpace(settings.HomeHiddenSections) && settings.HomeHiddenSections != HomeSectionKey.NoneHidden)
        {
            var hidden = settings.HomeHiddenSections
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Concat(HomeSectionKey.DefaultHidden)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            settings.HomeHiddenSections = string.Join(",", hidden);
            context.SaveChanges();
        }

        try
        {
            File.WriteAllText(marker, "Continue reading, Up next and Needs attention were switched off once for the redesigned Home.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DiagnosticsService.LogMilestone($"Home layout marker not written ({ex.Message}).");
        }
    }
}
