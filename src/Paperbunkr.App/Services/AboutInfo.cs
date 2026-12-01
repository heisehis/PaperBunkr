using System.Runtime.InteropServices;

namespace Paperbunkr.App.Services;

public static class AboutInfo
{
    public static string VersionReport()
        => VersionReport(ReleaseVersion.DisplayString, ReleaseVersion.BuildMetadata, RuntimeInformation.OSDescription,
            RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(), RuntimeInformation.FrameworkDescription);

    public static string VersionReport(string version, string? build, string os, string architecture, string framework)
    {
        string buildPart = string.IsNullOrWhiteSpace(build) ? string.Empty : $" (build {build})";
        return $"Paperbunkr {version}{buildPart}\n{os.Trim()} ({architecture})\n{framework.Trim()}";
    }
}
