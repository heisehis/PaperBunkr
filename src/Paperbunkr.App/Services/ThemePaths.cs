using System;
using System.IO;

namespace Paperbunkr.App.Services;

public static class ThemePaths
{
    public static string InstalledDirectory { get; set; } = BuildDefaultDirectory("skins");

    public static string ExtractedDirectory { get; set; } = BuildDefaultDirectory("skins-extracted");

    private static string BuildDefaultDirectory(string leaf)
    {
        return Paperbunkr.Data.AppDataPaths.Combine(leaf);
    }
}
