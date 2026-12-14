using System;
using System.IO;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public static class LibraryLayoutUpgrade
{
    public const string MarkerName = "library-longbox.applied";

    public static void Run(PaperbunkrDbContext context, string? folder = null)
    {
        folder ??= Path.GetDirectoryName(PaperbunkrDbContext.DatabasePathOverride ?? PaperbunkrDbContext.GetDefaultDatabasePath()) ?? ".";
        string marker = Path.Combine(folder, MarkerName);
        if (File.Exists(marker))
        {
            return;
        }

        context.GetOrCreateAppSettings().IsLibraryPreviewPanelVisible = false;
        context.SaveChanges();

        try
        {
            File.WriteAllText(marker, "The details panel was switched off once for the redesigned Library.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DiagnosticsService.LogMilestone($"Library layout marker not written ({ex.Message}).");
        }
    }
}
