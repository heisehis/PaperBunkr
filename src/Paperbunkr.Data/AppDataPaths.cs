using System;
using System.IO;

namespace Paperbunkr.Data;

public static class AppDataPaths
{
    public const string EnvironmentVariableName = "PAPERBUNKR_DATA_DIR";

    public static string? RootOverride { get; set; } = ReadEnvironmentOverride();

    public static string Root => RootOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Paperbunkr");

    public static string LocalRoot => RootOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Paperbunkr");

    public static string Combine(params string[] segments) => Path.Combine(Root, Path.Combine(segments));

    private static string? ReadEnvironmentOverride()
    {
        string? raw = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        return string.IsNullOrWhiteSpace(raw) ? null : Path.GetFullPath(raw.Trim());
    }
}
