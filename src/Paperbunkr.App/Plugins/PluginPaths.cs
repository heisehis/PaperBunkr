using System;
using System.IO;

namespace Paperbunkr.App.Plugins;

public static class PluginPaths
{
    public static string RootDirectory { get; set; } = BuildDefaultDirectory();

    public static string StagingDirectory { get; set; } = BuildDefaultStagingDirectory();

    private static string BuildDefaultDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("plugins");
    }

    private static string BuildDefaultStagingDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("plugin-staging");
    }
}
