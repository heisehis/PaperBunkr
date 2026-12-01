using System;
using System.Reflection;

namespace Paperbunkr.App.Services;

public static class ReleaseVersion
{
    public static Version Current =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);

    public static string DisplayString => $"{Current.Major}.{Current.Minor}.{Current.Build}-beta";

    public static string? BuildMetadata
    {
        get
        {
            string? info = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            int plus = info?.IndexOf('+') ?? -1;
            return plus >= 0 && plus < info!.Length - 1 ? info[(plus + 1)..] : null;
        }
    }

    public static string DisplayStringWithBuild =>
        BuildMetadata is { Length: > 0 } meta ? $"{DisplayString}+{meta}" : DisplayString;

    public static bool TryParseHeading(string? headingVersion, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(headingVersion))
        {
            return false;
        }

        string core = headingVersion.Trim();
        int cut = core.IndexOfAny(['-', '+']);
        if (cut >= 0)
        {
            core = core[..cut];
        }

        if (!Version.TryParse(core, out var parsed))
        {
            return false;
        }

        version = new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0));
        return true;
    }

    public static bool IsNewerThan(Version candidate, Version baseline)
    {
        return ThreePart(candidate) > ThreePart(baseline);
    }

    private static Version ThreePart(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
}
